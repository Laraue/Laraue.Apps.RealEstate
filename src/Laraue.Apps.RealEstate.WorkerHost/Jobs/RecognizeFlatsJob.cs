using System.Net;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.WorkerHost.Jobs;

/// <summary>
/// Grades the photos of the flats that have no grade yet and saves the grade of each flat, together with the tags
/// of its description. Flats that are graded already, but have no tags of the current text model, get the tags first.
/// </summary>
public sealed class RecognizeFlatsJob(
    AdvertisementsDbContext dbContext,
    IPhotoRecognizer recognizer,
    IDescriptionTagger tagger,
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
    private const int BackfillBatchSize = 200;

    public override async Task<TimeSpan> ExecuteAsync(
        JobState<EmptyJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        await TagGradedFlatsAsync(stoppingToken);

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
                // nothing to grade, the model need not stay in memory
                recognizer.Release();

                return WaitUntilNextFire;
            }

            var text = TagText(flat);

            if (FlatRating.IsUnfinished(flat.Condition, flat.BuildingStatus))
            {
                await SaveRatingAsync(flat, FlatRating.Unknown, FlatResult.Unfinished, text, stoppingToken);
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
                    recognizer.Release();

                    return WaitAfterFailures;
                }

                continue;
            }

            failuresInRow = 0;
            var rating = FlatRating.Calculate(images
                .Where(x => x.PhotoType is not null)
                .Select(x => new PhotoRecognition(x.PhotoType!.Value, x.Grade)), text.Tags);
            await SaveRatingAsync(
                flat,
                rating,
                rating.Grade is null ? FlatResult.NoGrade : FlatResult.Graded,
                text,
                stoppingToken);
        }

        return WaitUntilNextFire;
    }

    /// <summary>
    /// The tags of the description of a flat, new ones when it has none or they come from another model file.
    /// </summary>
    private TextState TagText(Advertisement flat)
    {
        if (flat.TextAnalyzedAt is not null && flat.TextModelVersion == tagger.Version)
        {
            return new TextState(flat.TextTags, flat.TextAnalyzedAt, flat.TextModelVersion, IsNew: false);
        }

        var tags = GetTags(
            flat.SourceType, flat.ShortDescription, flat.Square, flat.FloorNumber, flat.Condition, flat.BuildingStatus);

        return new TextState(tags, dateTimeProvider.UtcNow, tagger.Version, IsNew: true);
    }

    /// <summary>
    /// The tags the model reads in the text, with the one that comes from the fields of the advertisement.
    /// </summary>
    private DescriptionTags GetTags(
        AdvertisementSource source,
        string? description,
        decimal square,
        int floorNumber,
        string? condition,
        string? buildingStatus)
    {
        var tags = tagger.Tag(description, square);

        return DeveloperListing.Matches(source, floorNumber, condition, buildingStatus)
            ? tags | DescriptionTags.DeveloperListing
            : tags;
    }

    /// <summary>
    /// Tags the descriptions of the flats that are graded and shown already, which have none. They stay shown.
    /// </summary>
    private async Task TagGradedFlatsAsync(CancellationToken cancellationToken)
    {
        var version = tagger.Version;
        var lastId = 0L;

        while (!cancellationToken.IsCancellationRequested)
        {
            dbContext.ChangeTracker.Clear();

            var batch = await dbContext.Advertisements
                .AsNoTracking()
                .Where(x => x.Id > lastId && x.DeletedAt == null && x.PredictedAt != null
                    && (x.TextAnalyzedAt == null || x.TextModelVersion != version))
                .OrderBy(x => x.Id)
                .Take(BackfillBatchSize)
                .Select(x => new
                {
                    x.Id,
                    x.CrawledAt,
                    x.SourceType,
                    x.ShortDescription,
                    x.Square,
                    x.FloorNumber,
                    x.Condition,
                    x.BuildingStatus,
                })
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
            {
                return;
            }

            foreach (var item in batch)
            {
                var tags = GetTags(
                    item.SourceType,
                    item.ShortDescription,
                    item.Square,
                    item.FloorNumber,
                    item.Condition,
                    item.BuildingStatus);
                var now = dateTimeProvider.UtcNow;

                // a flat changed by the crawler meanwhile keeps no tags and is taken again by the next run
                var updated = await dbContext.Advertisements
                    .Where(x => x.Id == item.Id && x.CrawledAt == item.CrawledAt)
                    .ExecuteUpdateAsync(update => update
                            .SetProperty(x => x.TextTags, tags)
                            .SetProperty(x => x.TextAnalyzedAt, now)
                            .SetProperty(x => x.TextModelVersion, version),
                        cancellationToken);

                if (updated > 0)
                {
                    metrics.TextTagged(tags);
                }
            }

            lastId = batch[^1].Id;
        }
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
        TextState text,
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
                    .SetProperty(x => x.TextTags, text.Tags)
                    .SetProperty(x => x.TextAnalyzedAt, text.AnalyzedAt)
                    .SetProperty(x => x.TextModelVersion, text.Version)
                    .SetProperty(x => x.PredictedAt, now)
                    .SetProperty(x => x.ReadyAt, now),
                cancellationToken);

        metrics.FlatDone(result);
        if (text.IsNew)
        {
            metrics.TextTagged(text.Tags);
        }

        logger.LogInformation(
            "Flat {Id}: grade {Grade}, confidence {Confidence}",
            flat.Id, rating.Grade, rating.Confidence);
    }

    /// <summary>
    /// What is saved about the description of a flat. <paramref name="IsNew"/> is false when the flat has tags already.
    /// </summary>
    private sealed record TextState(DescriptionTags Tags, DateTime? AnalyzedAt, int? Version, bool IsNew);
}
