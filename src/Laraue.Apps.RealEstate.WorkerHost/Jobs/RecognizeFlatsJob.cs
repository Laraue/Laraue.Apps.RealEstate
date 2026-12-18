using System.Net;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.WorkerHost.Jobs;

/// <summary>
/// Grades the photos of the flats that have no grade yet and saves the grade of each flat.
/// </summary>
public sealed class RecognizeFlatsJob(
    AdvertisementsDbContext dbContext,
    IPhotoRecognizer recognizer,
    HttpClient client,
    IOptions<RecognitionOptions> options,
    IDateTimeProvider dateTimeProvider,
    WorkerMetrics metrics,
    ILogger<RecognizeFlatsJob> logger)
    : BaseJob
{
    private static readonly TimeSpan WaitUntilNextFire = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan WaitAfterFailures = TimeSpan.FromMinutes(10);
    private const int MaxFailuresInRow = 3;

    public override async Task<TimeSpan> ExecuteAsync(
        JobState<EmptyJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        // flats whose photos were not received, they are tried again on the next run
        var postponed = new List<long>();
        var failuresInRow = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            dbContext.ChangeTracker.Clear();

            var flat = await dbContext.Advertisements
                .Include(x => x.LinkedImages)
                .ThenInclude(x => x.Image)
                .Where(x => x.PredictedAt == null && x.DeletedAt == null)
                .Where(x => !postponed.Contains(x.Id))
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync(stoppingToken);

            if (flat is null)
            {
                return WaitUntilNextFire;
            }

            if (FlatRating.IsUnfinished(flat.Condition, flat.BuildingStatus))
            {
                await SaveRatingAsync(flat, FlatRating.Unknown, FlatResult.Unfinished, stoppingToken);
                continue;
            }

            var images = flat.LinkedImages.Select(x => x.Image).ToArray();
            var received = await RecognizeAsync(images, stoppingToken);

            // photos recognized so far are kept, they are not downloaded again
            await dbContext.SaveChangesAsync(stoppingToken);

            if (!received)
            {
                postponed.Add(flat.Id);
                metrics.FlatDone(FlatResult.Postponed);
                if (++failuresInRow >= MaxFailuresInRow)
                {
                    logger.LogWarning("Photos are not received, pausing");
                    metrics.RecognitionPaused();

                    return WaitAfterFailures;
                }

                continue;
            }

            failuresInRow = 0;
            var rating = FlatRating.Calculate(images
                .Where(x => x.PhotoType is not null)
                .Select(x => new PhotoRecognition(x.PhotoType!.Value, x.Grade)));
            await SaveRatingAsync(
                flat,
                rating,
                rating.Grade is null ? FlatResult.NoGrade : FlatResult.Graded,
                stoppingToken);
        }

        return WaitUntilNextFire;
    }

    /// <summary>
    /// False when some photo could not be received now but may be later.
    /// </summary>
    private async Task<bool> RecognizeAsync(Image[] images, CancellationToken cancellationToken)
    {
        foreach (var image in images.Where(x => x.PhotoType is null))
        {
            await Task.Delay(options.Value.RequestDelay, cancellationToken);

            byte[] file;
            try
            {
                using var response = await client.GetAsync(image.Url, cancellationToken);

                // the photo is gone
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    metrics.PhotoDone(PhotoResult.Gone);
                    continue;
                }

                response.EnsureSuccessStatusCode();
                file = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(e, "Photo {Url} was not received", image.Url);
                metrics.PhotoDone(PhotoResult.NotReceived);

                return false;
            }

            var recognition = recognizer.Recognize(file);
            if (recognition is null)
            {
                logger.LogWarning("Photo {Url} is not an image", image.Url);
                metrics.PhotoDone(PhotoResult.NotImage);
                continue;
            }

            image.PhotoType = recognition.Type;
            image.Grade = recognition.Grade;
            metrics.PhotoDone(PhotoResult.Recognized);
        }

        return true;
    }

    private async Task SaveRatingAsync(
        Advertisement flat,
        FlatRating rating,
        FlatResult result,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        // a flat changed by the crawler meanwhile stays unscored and is taken again
        await dbContext.Advertisements
            .Where(x => x.Id == flat.Id && x.CrawledAt == flat.CrawledAt)
            .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.RenovationRating, rating.Grade)
                    .SetProperty(x => x.RatingConfidence, rating.Confidence)
                    .SetProperty(x => x.IsDesign, rating.IsDesign)
                    .SetProperty(x => x.PredictedAt, now)
                    .SetProperty(x => x.ReadyAt, now),
                cancellationToken);

        metrics.FlatDone(result);
        logger.LogInformation(
            "Flat {Id}: grade {Grade}, confidence {Confidence}",
            flat.Id, rating.Grade, rating.Confidence);
    }
}
