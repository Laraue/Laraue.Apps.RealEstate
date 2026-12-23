using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

public enum PhotoDownloadStatus
{
    Received,

    /// <summary>The photo no longer exists.</summary>
    Gone,

    /// <summary>The site does not give the photo: it is closed, or the site refuses all requests now.</summary>
    Refused,

    /// <summary>Network failure or timeout, may work later.</summary>
    NotReceived,
}

/// <summary>
/// <paramref name="File"/> is empty unless the photo is received.
/// </summary>
public sealed record PhotoDownload(PhotoDownloadStatus Status, byte[] File);

/// <summary>
/// Downloads photos of flats, with the configured pause before each one.
/// </summary>
public sealed class PhotoClient(
    HttpClient client,
    IOptions<RecognitionOptions> options,
    ILogger<PhotoClient> logger)
{
    public async Task<PhotoDownload> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        await Task.Delay(options.Value.RequestDelay, cancellationToken);

        try
        {
            using var response = await client.GetAsync(url, cancellationToken);
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotFound or HttpStatusCode.Gone:
                    return new PhotoDownload(PhotoDownloadStatus.Gone, []);
                case HttpStatusCode.Forbidden:
                    return new PhotoDownload(PhotoDownloadStatus.Refused, []);
            }

            response.EnsureSuccessStatusCode();

            return new PhotoDownload(
                PhotoDownloadStatus.Received,
                await response.Content.ReadAsByteArrayAsync(cancellationToken));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "Photo {Url} was not received", url);

            return new PhotoDownload(PhotoDownloadStatus.NotReceived, []);
        }
    }
}
