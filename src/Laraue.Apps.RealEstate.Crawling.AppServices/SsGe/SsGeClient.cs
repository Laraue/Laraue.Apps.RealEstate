using System.Net;
using System.Text;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

public interface ISsGeClient
{
    /// <summary>
    /// Read a page of the list of flats for sale.
    /// </summary>
    Task<string> GetListPageAsync(int page, CancellationToken cancellationToken = default);

    /// <summary>
    /// Read the page of one flat, null when it no longer exists.
    /// </summary>
    Task<string?> GetFlatPageAsync(string link, CancellationToken cancellationToken = default);
}

/// <summary>
/// The site refused to answer; asking again right away is not allowed.
/// </summary>
public sealed class SiteRefusedException(string message, TimeSpan? retryAfter = null) : Exception(message)
{
    public SiteRefusedException(HttpStatusCode status, TimeSpan? retryAfter = null)
        : this($"The site answered {(int)status}", retryAfter)
    {
    }

    /// <summary>
    /// How long the site asked to wait, when it said so.
    /// </summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>
/// The request took more traffic than the limit of the paid proxy, so the rest of the answer was not read.
/// </summary>
public sealed class ResponseTooLargeException(long limit)
    : HttpRequestException($"The request took more than {limit} bytes of proxy traffic");

/// <summary>
/// Sends one request at a time, with a pause between them. Register as a singleton.
/// When the paid proxy is used, <paramref name="proxyTraffic"/> is the counter of its connections and a request
/// that takes more traffic than the limit is dropped.
/// </summary>
public sealed class SsGeClient(
    HttpClient httpClient,
    IOptions<SsGeCrawlerOptions> options,
    ProxyTraffic? proxyTraffic = null) : ISsGeClient
{
    private const string Host = "https://home.ss.ge";

    private readonly SemaphoreSlim _turn = new(1, 1);
    private DateTime _nextRequestAt = DateTime.MinValue;

    public async Task<string> GetListPageAsync(int page, CancellationToken cancellationToken = default)
    {
        var url = string.Format(options.Value.ListUrl, page);

        return await GetAsync(url, cancellationToken)
            ?? throw new HttpRequestException($"List page {page} was not found");
    }

    public Task<string?> GetFlatPageAsync(string link, CancellationToken cancellationToken = default)
    {
        return GetAsync(Host + link, cancellationToken);
    }

    private async Task<string?> GetAsync(string url, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            var wait = _nextRequestAt - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd(options.Value.UserAgent);

            // the traffic of this request is what the counter grows by, requests do not overlap
            var trafficBefore = proxyTraffic?.Received ?? 0;

            // the body is read below, so a huge answer can be dropped before it is downloaded
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                throw new SiteRefusedException(response.StatusCode);
            }

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();

            return proxyTraffic is not null && options.Value.Evomi is { Enabled: true } evomi
                ? await ReadLimitedAsync(
                    response.Content, evomi.MaxResponseBytes, () => proxyTraffic.Received - trafficBefore, cancellationToken)
                : await response.Content.ReadAsStringAsync(cancellationToken);
        }
        finally
        {
            _nextRequestAt = DateTime.UtcNow + options.Value.RequestDelay;
            _turn.Release();
        }
    }

    /// <summary>
    /// Reads the decoded body and stops when the request has taken more than the limit from the proxy.
    /// </summary>
    /// <param name="requestTraffic">Bytes of this request on the wire so far.</param>
    private static async Task<string> ReadLimitedAsync(
        HttpContent content, long limit, Func<long> requestTraffic, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var body = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            if (requestTraffic() > limit)
            {
                throw new ResponseTooLargeException(limit);
            }

            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            body.Write(buffer, 0, read);
        }

        return GetEncoding(content.Headers.ContentType?.CharSet).GetString(body.GetBuffer(), 0, (int)body.Length);
    }

    private static Encoding GetEncoding(string? charSet)
    {
        try
        {
            return charSet is null ? Encoding.UTF8 : Encoding.GetEncoding(charSet.Trim('"'));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }
}
