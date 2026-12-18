using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.Extensions.Hosting;
using Laraue.Crawling.Crawler;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Advertisement = Laraue.Apps.RealEstate.Crawling.Contracts.Advertisement;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;

/// <summary>
/// What reading one flat page gave.
/// </summary>
public sealed record TbilisiRentFlat
{
    public required long Id { get; init; }

    /// <summary>
    /// Null when the page can't be read, it is tried again in the next session.
    /// </summary>
    public TbilisiRentPage? Page { get; init; }
}

/// <summary>
/// A session reads the sitemap, archives flats that left it, and reads the new flats and the oldest saved ones.
/// </summary>
public sealed class TbilisiRentCrawlerJob(
    ILogger<TbilisiRentCrawlerJob> logger,
    IOptions<TbilisiRentCrawlerOptions> options,
    IDateTimeProvider dateTimeProvider,
    AdvertisementsDbContext dbContext,
    IAdvertisementProcessor processor,
    ITbilisiRentClient client,
    CrawlerMetrics metrics)
    : BaseCrawlerJob<TbilisiRentFlat, long, TbilisiRentState>(logger)
{
    private const AdvertisementSource Source = AdvertisementSource.TbilisiRent;
    private const string MetricsSource = "tbilisi-rent";

    private readonly TbilisiRentCrawlerOptions _options = options.Value;

    protected override async Task<long> GetNextLinkAsync(
        JobState<TbilisiRentState> state,
        CancellationToken cancellationToken = default)
    {
        if (!state.JobData.QueueBuilt)
        {
            await GuardAsync("sitemap", () => BuildQueueAsync(state, cancellationToken), cancellationToken);
            await UpdateStateAsync(state, cancellationToken);
        }

        return state.JobData.Queue.Count > 0
            ? state.JobData.Queue[0]
            : throw new SessionInterruptedException("All pages are read");
    }

    protected override Task<TbilisiRentFlat> ParseLinkAsync(
        long id,
        JobState<TbilisiRentState> state,
        CancellationToken cancellationToken = default)
    {
        return GuardAsync($"flat {id}", async () =>
        {
            var html = await client.GetFlatPageAsync(id, cancellationToken);
            if (html is null)
            {
                return new TbilisiRentFlat { Id = id, Page = new TbilisiRentPage { IsSale = false } };
            }

            try
            {
                return new TbilisiRentFlat { Id = id, Page = TbilisiRentPageParser.ParseDetail(html) };
            }
            catch (Exception e) when (e is FormatException or KeyNotFoundException
                or InvalidOperationException or System.Text.Json.JsonException)
            {
                logger.LogWarning(e, "Flat {Id} can't be read, skipped", id);
                return new TbilisiRentFlat { Id = id };
            }
        }, cancellationToken);
    }

    protected override async Task AfterLinkParsedAsync(
        long id,
        TbilisiRentFlat model,
        JobState<TbilisiRentState> state,
        CancellationToken cancellationToken = default)
    {
        metrics.PageRead(MetricsSource);

        if (model.Page is null)
        {
            metrics.FlatSkipped(MetricsSource);
        }
        else if (model.Page.Advertisement is { } advertisement)
        {
            if (await SaveAsync(advertisement, cancellationToken) is { } savedId)
            {
                state.JobData.UpdatedAdvertisements.Add(savedId);
                metrics.FlatsSaved(MetricsSource, 1);
            }
        }
        else
        {
            // a rental, a removed page, or a sale that is not active
            if (model.Page.IsSale)
            {
                metrics.FlatSkipped(MetricsSource);
            }

            await ArchiveAsync([id.ToString()], cancellationToken);
            state.JobData.SkippedIds.Add(id);
        }

        state.JobData.Queue.RemoveAt(0);
        await UpdateStateAsync(state, cancellationToken);
    }

    protected override TimeSpan GetTimeToWait()
    {
        return _options.TimeBetweenSessions;
    }

    protected override Task OnSessionStartAsync(
        JobState<TbilisiRentState> state,
        CancellationToken cancellationToken = default)
    {
        // a session continues after a restart
        if (state.JobData.FinishedAt is null && state.JobData.StartedAt is not null)
        {
            return Task.CompletedTask;
        }

        state.JobData.StartedAt = dateTimeProvider.UtcNow;
        state.JobData.FinishedAt = null;
        state.JobData.QueueBuilt = false;
        state.JobData.Queue = [];
        state.JobData.UpdatedAdvertisements = [];

        return Task.CompletedTask;
    }

    protected override async Task OnSessionFinishAsync(
        JobState<TbilisiRentState> state,
        CancellationToken cancellationToken = default)
    {
        state.JobData.FinishedAt = dateTimeProvider.UtcNow;

        dbContext.ChangeTracker.Clear();
        dbContext.CrawlingSessions.Add(new CrawlingSession
        {
            StartedAt = state.JobData.StartedAt.GetValueOrDefault(),
            FinishedAt = state.JobData.FinishedAt.GetValueOrDefault(),
            AdvertisementSource = Source,
            AffectedAdvertisements = state.JobData.UpdatedAdvertisements
                .Select(x => new CrawlingSessionAdvertisement { AdvertisementId = x })
                .ToList(),
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        metrics.SessionFinished(
            MetricsSource,
            state.JobData.UpdatedAdvertisements.Count > 0 ? SessionResult.Saved : SessionResult.NothingNew,
            state.JobData.UpdatedAdvertisements.Count,
            state.JobData.FinishedAt.GetValueOrDefault());

        logger.LogInformation("The session saved {Count} flats", state.JobData.UpdatedAdvertisements.Count);
    }

    private async Task BuildQueueAsync(JobState<TbilisiRentState> state, CancellationToken cancellationToken)
    {
        var listed = TbilisiRentPageParser.ParseSitemap(await client.GetSitemapAsync(cancellationToken));
        if (listed.Length == 0)
        {
            throw new FormatException("The sitemap has no flats");
        }

        var listedSet = listed.ToHashSet();
        var now = dateTimeProvider.UtcNow;

        var known = (await dbContext.Advertisements
                .AsNoTracking()
                .Where(x => x.SourceType == Source)
                .Select(x => new { x.SourceId, x.CrawledAt, x.DeletedAt })
                .ToListAsync(cancellationToken))
            .Select(x => new { Id = long.Parse(x.SourceId), x.CrawledAt, x.DeletedAt })
            .ToArray();
        var active = known.Where(x => x.DeletedAt is null).ToArray();

        // a flat that left the sitemap is gone
        var removed = active.Where(x => !listedSet.Contains(x.Id)).Select(x => x.Id.ToString()).ToArray();
        if (removed.Length * 2 > active.Length && active.Length >= 10)
        {
            // a broken sitemap must not empty the site
            throw new FormatException($"The sitemap lost {removed.Length} of {active.Length} saved flats");
        }

        await ArchiveAsync(removed, cancellationToken);

        var knownIds = known.Select(x => x.Id).ToHashSet();
        var created = listed
            .Where(x => !knownIds.Contains(x) && !state.JobData.SkippedIds.Contains(x))
            .OrderDescending()
            .Take(_options.MaxNewPerSession);

        var refreshed = active
            .Where(x => listedSet.Contains(x.Id) && x.CrawledAt < now - _options.RefreshAfter)
            .OrderBy(x => x.CrawledAt)
            .Take(_options.MaxRefreshPerSession)
            .Select(x => x.Id);

        state.JobData.Queue = created.Concat(refreshed).ToList();
        state.JobData.QueueBuilt = true;

        logger.LogInformation(
            "The sitemap lists {Listed} flats: {Removed} left it, {Queue} pages to read",
            listed.Length,
            removed.Length,
            state.JobData.Queue.Count);
    }

    /// <summary>
    /// Saves the flat when it is new or changed, otherwise only remembers that it is still listed.
    /// </summary>
    private async Task<long?> SaveAsync(Advertisement advertisement, CancellationToken cancellationToken)
    {
        var saved = await dbContext.Advertisements
            .AsNoTracking()
            .Where(x => x.SourceType == Source && x.SourceId == advertisement.Id)
            .Select(x => new
            {
                x.ListedPrice, x.Square, x.FloorNumber, x.Condition, x.BuildingStatus, x.DeletedAt,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (saved is not null
            && saved.DeletedAt is null
            && saved.ListedPrice == advertisement.ListedPrice
            && saved.Square == advertisement.Square
            && saved.FloorNumber == advertisement.FloorNumber
            && saved.Condition == advertisement.Condition
            && saved.BuildingStatus == advertisement.BuildingStatus)
        {
            var now = dateTimeProvider.UtcNow;
            await dbContext.Advertisements
                .Where(x => x.SourceType == Source && x.SourceId == advertisement.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(a => a.CrawledAt, now), cancellationToken);

            return null;
        }

        var ids = await processor.ProcessAsync([advertisement], Source, _options.CityId, cancellationToken);

        return ids.Single();
    }

    private async Task ArchiveAsync(string[] sourceIds, CancellationToken cancellationToken)
    {
        if (sourceIds.Length == 0)
        {
            return;
        }

        var now = dateTimeProvider.UtcNow;
        var archived = await dbContext.Advertisements
            .Where(x => x.SourceType == Source && x.DeletedAt == null && sourceIds.Contains(x.SourceId))
            .ExecuteUpdateAsync(x => x.SetProperty(a => a.DeletedAt, now), cancellationToken);

        if (archived > 0)
        {
            logger.LogInformation("{Count} flats are not for sale any more, archived", archived);
        }
    }

    /// <summary>
    /// Turns a failure of the site into a pause: an exception that leaves the job stops the whole host.
    /// </summary>
    private async Task<T> GuardAsync<T>(string what, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        try
        {
            return await action();
        }
        catch (SiteRefusedException e)
        {
            metrics.PageFailed(MetricsSource, PageFailure.Blocked);
            // the same page is tried again after the pause
            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(e.RetryAfter ?? _options.PauseWhenBlocked, cancellationToken));
        }
        catch (Exception e) when (e is FormatException or KeyNotFoundException or System.Text.Json.JsonException)
        {
            logger.LogError(e, "The {What} can't be read, has the site changed?", what);
            metrics.PageFailed(MetricsSource, PageFailure.ParseFailed);

            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenBlocked, cancellationToken));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "The {What} was not received", what);
            metrics.PageFailed(MetricsSource, PageFailure.Unreachable);

            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenUnreachable, cancellationToken));
        }
    }

    private Task GuardAsync(string what, Func<Task> action, CancellationToken cancellationToken)
    {
        return GuardAsync<object?>(what, async () =>
        {
            await action();
            return null;
        }, cancellationToken);
    }
}
