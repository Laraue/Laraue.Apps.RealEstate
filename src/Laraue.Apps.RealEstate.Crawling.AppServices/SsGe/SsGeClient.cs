using System.Net;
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
public sealed class SiteRefusedException(HttpStatusCode status, TimeSpan? retryAfter = null)
    : Exception($"The site answered {(int)status}")
{
    /// <summary>
    /// How long the site asked to wait, when it said so.
    /// </summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>
/// Sends one request at a time, with a pause between them. Register as a singleton.
/// </summary>
public sealed class SsGeClient(HttpClient httpClient, IOptions<SsGeCrawlerOptions> options) : ISsGeClient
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

            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                throw new SiteRefusedException(response.StatusCode);
            }

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        finally
        {
            _nextRequestAt = DateTime.UtcNow + options.Value.RequestDelay;
            _turn.Release();
        }
    }
}
