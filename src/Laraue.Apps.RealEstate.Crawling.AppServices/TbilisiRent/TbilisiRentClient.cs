using System.Globalization;
using System.Net;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;

public interface ITbilisiRentClient
{
    /// <summary>
    /// Read the sitemap, which lists the pages of all flats.
    /// </summary>
    Task<string> GetSitemapAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Read the page of one flat, null when it no longer exists.
    /// </summary>
    Task<string?> GetFlatPageAsync(long id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sends one request at a time, with a pause between them. Register as a singleton.
/// </summary>
public sealed class TbilisiRentClient(HttpClient httpClient, IOptions<TbilisiRentCrawlerOptions> options)
    : ITbilisiRentClient
{
    private readonly SemaphoreSlim _turn = new(1, 1);
    private DateTime _nextRequestAt = DateTime.MinValue;

    public async Task<string> GetSitemapAsync(CancellationToken cancellationToken = default)
    {
        return await GetAsync(options.Value.SitemapUrl, cancellationToken)
            ?? throw new HttpRequestException("The sitemap was not found");
    }

    public Task<string?> GetFlatPageAsync(long id, CancellationToken cancellationToken = default)
    {
        return GetAsync(string.Format(CultureInfo.InvariantCulture, options.Value.FlatUrl, id), cancellationToken);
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
                var retryAfter = response.Headers.RetryAfter;
                var pause = retryAfter?.Delta
                    ?? (retryAfter?.Date is { } date ? date - DateTimeOffset.UtcNow : (TimeSpan?)null);

                throw new SiteRefusedException(response.StatusCode, pause > TimeSpan.Zero ? pause : null);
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
