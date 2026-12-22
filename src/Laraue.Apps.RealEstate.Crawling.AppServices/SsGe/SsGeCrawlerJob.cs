using Laraue.Apps.RealEstate.Contracts;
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

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

/// <summary>
/// What one list page gave.
/// </summary>
public sealed record SsGeListPage
{
    public required int FlatsOnPage { get; init; }

    /// <summary>
    /// The new and changed flats, read from their own pages.
    /// </summary>
    public required Advertisement[] Advertisements { get; init; }

    /// <summary>
    /// The latest <see cref="SsGeListItem.OrderedAt"/> on the page, null when the page has no dates.
    /// </summary>
    public DateTime? NewestOrderedAt { get; init; }
}

public sealed class SsGeCrawlerJob(
    ILogger<SsGeCrawlerJob> logger,
    IOptions<SsGeCrawlerOptions> options,
    IDateTimeProvider dateTimeProvider,
    AdvertisementsDbContext dbContext,
    IAdvertisementProcessor processor,
    ISsGeClient client,
    CrawlerMetrics metrics)
    : BaseCrawlerJob<SsGeListPage, int, State>(logger)
{
    private const AdvertisementSource Source = AdvertisementSource.SsGe;
    /// <summary>
    /// The value of the <c>source</c> label of the crawler metrics.
    /// </summary>
    public const string MetricsSource = "ss.ge";

    private readonly SsGeCrawlerOptions _options = options.Value;

    protected override Task<int> GetNextLinkAsync(JobState<State> state, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(state.JobData.LastPage);
    }

    protected override async Task<SsGeListPage> ParseLinkAsync(
        int page,
        JobState<State> state,
        CancellationToken cancellationToken = default)
    {
        var advertisements = new List<Advertisement>();

        try
        {
            var items = SsGePageParser.ParseList(await client.GetListPageAsync(page, cancellationToken));
            var changed = await GetNewOrChangedAsync(items, cancellationToken);

            foreach (var item in changed)
            {
                var html = await client.GetFlatPageAsync(item.Link, cancellationToken);

                try
                {
                    if (html is not null && SsGePageParser.ParseDetail(html, item) is { } advertisement)
                    {
                        advertisements.Add(advertisement);
                    }
                    else
                    {
                        metrics.FlatSkipped(MetricsSource);
                    }
                }
                catch (Exception e) when (e is FormatException or KeyNotFoundException
                    or InvalidOperationException or System.Text.Json.JsonException)
                {
                    logger.LogWarning(e, "Flat {Link} can't be read, skipped", item.Link);
                    metrics.FlatSkipped(MetricsSource);
                }
            }

            return new SsGeListPage
            {
                FlatsOnPage = items.Length,
                Advertisements = advertisements.ToArray(),
                NewestOrderedAt = items.Max(x => x.OrderedAt),
            };
        }
        catch (SiteRefusedException e)
        {
            logger.LogWarning(e, "The site refused a request of list page {Page}, it is tried again after a pause", page);
            metrics.PageFailed(MetricsSource, PageFailure.Blocked);

            // the next try finds these flats unchanged and doesn't download them again
            await SaveAsync(advertisements, state, cancellationToken);
            await UpdateStateAsync(state, cancellationToken);

            // the same page is tried again after a long pause
            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenBlocked, cancellationToken));
        }
        catch (ResponseTooLargeException e)
        {
            logger.LogWarning(e, "Page {Page} is too large for the proxy, it is tried again", page);
            metrics.PageFailed(MetricsSource, PageFailure.TooLarge);

            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenUnreachable, cancellationToken));
        }
        // an exception that leaves the job stops the whole host
        catch (Exception e) when (e is FormatException or KeyNotFoundException or System.Text.Json.JsonException)
        {
            logger.LogError(e, "List page {Page} can't be read, has the site changed?", page);
            metrics.PageFailed(MetricsSource, PageFailure.ParseFailed);

            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenBlocked, cancellationToken));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "Page {Page} was not received", page);
            metrics.PageFailed(MetricsSource, PageFailure.Unreachable);

            throw new CrawlerHasBeenDetectedException(
                e.Message,
                () => Task.Delay(_options.PauseWhenUnreachable, cancellationToken));
        }
    }

    private async Task<int> SaveAsync(
        IReadOnlyCollection<Advertisement> advertisements,
        JobState<State> state,
        CancellationToken cancellationToken)
    {
        var saved = await processor.ProcessAsync(advertisements, Source, _options.CityId, cancellationToken);
        metrics.FlatsSaved(MetricsSource, saved.Length);
        state.JobData.UpdatedAdvertisements.UnionWith(saved);

        return saved.Length;
    }

    private async Task<SsGeListItem[]> GetNewOrChangedAsync(
        SsGeListItem[] items,
        CancellationToken cancellationToken)
    {
        var usable = items.Where(x => x.ListedPrice > 0 && x.Square > 0).ToArray();
        var ids = usable.Select(x => x.Id).ToArray();

        var known = await dbContext.Advertisements
            .AsNoTracking()
            .Where(x => x.SourceType == Source && ids.Contains(x.SourceId))
            .Select(x => new { x.SourceId, x.ListedPrice, x.Currency, x.Square, x.FloorNumber })
            .ToDictionaryAsync(x => x.SourceId, cancellationToken);

        var unchanged = new List<string>();
        var changed = new List<SsGeListItem>();
        foreach (var item in usable)
        {
            if (known.TryGetValue(item.Id, out var saved)
                && saved.ListedPrice == item.ListedPrice
                && saved.Currency == item.Currency
                && saved.Square == item.Square
                && saved.FloorNumber == item.FloorNumber)
            {
                unchanged.Add(item.Id);
            }
            else
            {
                changed.Add(item);
            }
        }

        // remember that these are still listed
        var now = dateTimeProvider.UtcNow;
        await dbContext.Advertisements
            .Where(x => x.SourceType == Source && unchanged.Contains(x.SourceId))
            .ExecuteUpdateAsync(x => x.SetProperty(a => a.CrawledAt, now), cancellationToken);

        return changed.ToArray();
    }

    protected override async Task AfterLinkParsedAsync(
        int page,
        SsGeListPage model,
        JobState<State> state,
        CancellationToken cancellationToken = default)
    {
        if (model.FlatsOnPage == 0)
        {
            state.JobData.EndedOnEmptyPage = true;
            throw new SessionInterruptedException($"Page {page} has no flats");
        }

        var saved = await SaveAsync(model.Advertisements, state, cancellationToken);
        metrics.PageRead(MetricsSource);
        logger.LogInformation("Page {Page}: saved {Count} of {Total} flats", page, saved, model.FlatsOnPage);

        state.JobData.LastPage++;
        await UpdateStateAsync(state, cancellationToken);

        // the list is sorted by time, so every flat after this page was seen by the previous session
        if (state.JobData.CutoffAt is { } cutoff && model.NewestOrderedAt < cutoff)
        {
            throw new SessionInterruptedException("The rest of the list was seen by the previous session");
        }

        if (page >= _options.MaxPagesPerSession)
        {
            if (state.JobData.CutoffAt is not null)
            {
                logger.LogWarning(
                    "The page limit of a session is reached before the previous session, flats on later pages are missed");
            }

            throw new SessionInterruptedException("The page limit of a session is reached");
        }
    }

    protected override TimeSpan GetTimeToWait()
    {
        return _options.TimeBetweenSessions;
    }

    protected override Task OnSessionStartAsync(JobState<State> state, CancellationToken cancellationToken = default)
    {
        // a session continues after a restart
        if (state.JobData.FinishedAt is null && state.JobData.StartedAt is not null)
        {
            return Task.CompletedTask;
        }

        state.JobData.StartedAt = dateTimeProvider.UtcNow;
        state.JobData.FinishedAt = null;
        state.JobData.UpdatedAdvertisements = new HashSet<long>();
        state.JobData.CutoffAt = state.JobData.PreviousSessionStartedAt - _options.SessionOverlap;
        state.JobData.EndedOnEmptyPage = false;
        state.JobData.LastPage = 1;

        return Task.CompletedTask;
    }

    protected override async Task OnSessionFinishAsync(
        JobState<State> state,
        CancellationToken cancellationToken = default)
    {
        state.JobData.FinishedAt = dateTimeProvider.UtcNow;

        // a page without flats means the site has changed, the next session must not trust this one
        if (!state.JobData.EndedOnEmptyPage)
        {
            state.JobData.PreviousSessionStartedAt = state.JobData.StartedAt;
        }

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

        var result = state.JobData.EndedOnEmptyPage
            ? SessionResult.EmptyPage
            : state.JobData.UpdatedAdvertisements.Count > 0 ? SessionResult.Saved : SessionResult.NothingNew;
        metrics.SessionFinished(
            MetricsSource,
            result,
            state.JobData.UpdatedAdvertisements.Count,
            state.JobData.FinishedAt.GetValueOrDefault());

        logger.LogInformation("The session saved {Count} flats", state.JobData.UpdatedAdvertisements.Count);
    }
}
