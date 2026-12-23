using Laraue.Apps.RealEstate.AppServices.Duplicates;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Core.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.WorkerHost.Jobs;

public sealed class FingerprintPhotosJobData
{
    /// <summary>
    /// The last photo taken by the current pass, zero when a new pass starts.
    /// </summary>
    public long LastImageId { get; set; }
}

/// <summary>
/// Downloads photos that have no fingerprint once more: the ones graded before fingerprints were saved, and the ones
/// of unfinished flats, which are not graded. Takes only the flats that look like another flat by their parameters.
/// Works in small batches, so new flats don't wait for their grade.
/// </summary>
[JobGroup(RecognizeFlatsJob.PhotoDownloads)]
public sealed class FingerprintPhotosJob(
    AdvertisementsDbContext dbContext,
    IPhotoRecognizer recognizer,
    PhotoClient client,
    WorkerMetrics metrics,
    ILogger<FingerprintPhotosJob> logger)
    : BaseJob<FingerprintPhotosJobData>
{
    private static readonly TimeSpan WaitBetweenBatches = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaitAfterFailures = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan WaitBetweenPasses = TimeSpan.FromHours(1);
    private const int MaxFailuresInRow = 3;
    private const int BatchSize = 100;

    public override async Task<TimeSpan> ExecuteAsync(
        JobState<FingerprintPhotosJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        var photos = await GetPhotosAsync(jobState.JobData.LastImageId, stoppingToken);
        var failuresInRow = 0;

        foreach (var photo in photos)
        {
            // a photo that is not received is left for the next pass, it must not stop the ones after it
            jobState.JobData.LastImageId = photo.Id;

            if (await SaveFingerprintAsync(photo, stoppingToken))
            {
                failuresInRow = 0;
            }
            else if (++failuresInRow >= MaxFailuresInRow)
            {
                logger.LogWarning("Photos are not received for fingerprints, pausing");

                return WaitAfterFailures;
            }
        }

        if (photos.Count == BatchSize)
        {
            return WaitBetweenBatches;
        }

        jobState.JobData.LastImageId = 0;

        return WaitBetweenPasses;
    }

    private async Task<List<Photo>> GetPhotosAsync(long lastImageId, CancellationToken cancellationToken)
    {
        // a flat without PredictedAt gets its fingerprints together with the grade
        var flats = dbContext.Advertisements.Where(x => x.DeletedAt == null && x.FloorNumber > 0);
        var flatIds = await flats
            .Where(x => x.PredictedAt != null)
            .Where(x => flats.Any(other => other.Id != x.Id
                && other.FloorNumber == x.FloorNumber
                && other.TotalFloorsNumber == x.TotalFloorsNumber
                && other.Square >= x.Square * DuplicateRules.MinAreaRatio
                && x.Square >= other.Square * DuplicateRules.MinAreaRatio))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return await dbContext.Images
            .Where(x => x.Id > lastImageId && x.Fingerprint == null)
            .Where(x => dbContext.AdvertisementImages.Any(link => link.ImageId == x.Id
                && flatIds.Contains(link.AdvertisementId)
                && dbContext.AdvertisementImages.Count(earlier =>
                    earlier.AdvertisementId == link.AdvertisementId
                    && earlier.ImageId < link.ImageId) < DuplicateRules.PhotosCompared))
            .OrderBy(x => x.Id)
            .Take(BatchSize)
            .Select(x => new Photo(x.Id, x.Url))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// False when the photo could not be received now but may be later.
    /// </summary>
    private async Task<bool> SaveFingerprintAsync(Photo photo, CancellationToken cancellationToken)
    {
        var download = await client.DownloadAsync(photo.Url, cancellationToken);

        // a refusal may be about all requests of the worker, so it says nothing about the photo
        if (download.Status is PhotoDownloadStatus.NotReceived or PhotoDownloadStatus.Refused)
        {
            metrics.FingerprintDone(PhotoResult.NotReceived);

            return false;
        }

        var fingerprint = download.Status == PhotoDownloadStatus.Received
            ? recognizer.GetFingerprint(download.File)
            : null;

        await dbContext.Images
            .Where(x => x.Id == photo.Id)
            .ExecuteUpdateAsync(
                update => update.SetProperty(x => x.Fingerprint, fingerprint ?? PhotoFingerprint.None),
                cancellationToken);

        metrics.FingerprintDone(download.Status == PhotoDownloadStatus.Gone
            ? PhotoResult.Gone
            : fingerprint is null ? PhotoResult.NotImage : PhotoResult.Recognized);

        return true;
    }

    private sealed record Photo(long Id, string Url);
}
