using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Laraue.Apps.RealEstate.Crawling.AppServices;

/// <summary>
/// How a crawling session ended. A session that can't read a page doesn't end: it waits and tries the page again,
/// which shows in <see cref="PageFailure"/> and in the time since the last finished session.
/// </summary>
public enum SessionResult
{
    /// <summary>At least one flat was saved.</summary>
    Saved,

    /// <summary>Every page was already known.</summary>
    NothingNew,

    /// <summary>A list page had no flats at all: the site has probably changed.</summary>
    EmptyPage,
}

public enum PageFailure
{
    /// <summary>The site refused the request.</summary>
    Blocked,

    /// <summary>The answer was bigger than the limit set for the paid proxy traffic.</summary>
    TooLarge,

    /// <summary>The list page has no data we know: the site has changed.</summary>
    ParseFailed,

    /// <summary>Network failure or timeout.</summary>
    Unreachable,
}

/// <summary>
/// Metrics of the crawlers, exported to Prometheus by the host. Register as a singleton.
/// </summary>
public sealed class CrawlerMetrics : IDisposable
{
    public const string MeterName = "Laraue.Apps.RealEstate.Crawler";

    private static readonly TimeSpan DatabaseReadInterval = TimeSpan.FromMinutes(1);

    private readonly Meter _meter;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;

    private readonly Counter<long> _sessions;
    private readonly Counter<long> _pageFailures;
    private readonly Counter<long> _pages;
    private readonly Counter<long> _flatsSaved;
    private readonly Counter<long> _flatsSkipped;
    private readonly Counter<long> _proxyTraffic;

    private readonly Lock _lock = new();
    private int _consecutivePageFailures;
    private long _lastSessionFlats;
    private double _lastSessionFinishedSeconds;
    private DateTime _lastDatabaseRead = DateTime.MinValue;

    public CrawlerMetrics(
        IMeterFactory meterFactory,
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _meter = meterFactory.Create(MeterName);

        _sessions = _meter.CreateCounter<long>(
            "crawler.sessions", description: "Finished crawling sessions by result");
        _pageFailures = _meter.CreateCounter<long>(
            "crawler.page_failures", description: "List pages that could not be read, they are tried again");
        _pages = _meter.CreateCounter<long>(
            "crawler.pages", description: "List pages read");
        _flatsSaved = _meter.CreateCounter<long>(
            "crawler.flats_saved", description: "New and changed flats saved");
        _flatsSkipped = _meter.CreateCounter<long>(
            "crawler.flats_skipped", description: "Flat pages that could not be read");

        _proxyTraffic = _meter.CreateCounter<long>(
            "crawler.proxy.traffic", unit: "By",
            description: "Bytes that went through a paid proxy, by direction, as the proxy bills them");

        _meter.CreateObservableGauge(
            "crawler.consecutive_page_failures",
            () => ReadLocked(() => _consecutivePageFailures),
            description: "Failures in a row on the current page, 0 when the last page was read");
        _meter.CreateObservableGauge(
            "crawler.last_session_flats",
            () => ReadLocked(() => _lastSessionFlats),
            description: "Flats saved by the last finished session");
        _meter.CreateObservableGauge(
            "crawler.last_session_finished.timestamp",
            () => ReadLastSessionFinished(),
            unit: "s",
            description: "When the last session finished, unix time, 0 if there was none");
    }

    public void PageRead(string source)
    {
        _pages.Add(1, Source(source));
        lock (_lock)
        {
            _consecutivePageFailures = 0;
        }
    }

    public void PageFailed(string source, PageFailure reason)
    {
        _pageFailures.Add(1, Source(source), new KeyValuePair<string, object?>("reason", ReasonName(reason)));
        lock (_lock)
        {
            _consecutivePageFailures++;
        }
    }

    public void FlatsSaved(string source, int count)
    {
        _flatsSaved.Add(count, Source(source));
    }

    public void FlatSkipped(string source)
    {
        _flatsSkipped.Add(1, Source(source));
    }

    /// <param name="direction"><c>sent</c> to the proxy or <c>received</c> from it.</param>
    public void ProxyTraffic(string source, string direction, long bytes)
    {
        _proxyTraffic.Add(bytes, Source(source), new KeyValuePair<string, object?>("direction", direction));
    }

    public void SessionFinished(string source, SessionResult result, int flatsSaved, DateTime finishedAt)
    {
        _sessions.Add(1, Source(source), new KeyValuePair<string, object?>("result", ResultName(result)));
        lock (_lock)
        {
            _lastSessionFlats = flatsSaved;
            _lastSessionFinishedSeconds = new DateTimeOffset(DateTime.SpecifyKind(finishedAt, DateTimeKind.Utc))
                .ToUnixTimeSeconds();
            _lastDatabaseRead = _dateTimeProvider.UtcNow;
        }
    }

    public void Dispose()
    {
        _meter.Dispose();
    }

    /// <summary>
    /// After a restart the last session is read from the database once a minute, so the time since it is right at once.
    /// </summary>
    private double ReadLastSessionFinished()
    {
        lock (_lock)
        {
            if (_dateTimeProvider.UtcNow - _lastDatabaseRead < DatabaseReadInterval)
            {
                return _lastSessionFinishedSeconds;
            }

            _lastDatabaseRead = _dateTimeProvider.UtcNow;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();
            var last = dbContext.CrawlingSessions
                .AsNoTracking()
                .Select(x => (DateTime?)x.FinishedAt)
                .Max();

            lock (_lock)
            {
                if (last is { } finishedAt)
                {
                    _lastSessionFinishedSeconds = Math.Max(
                        _lastSessionFinishedSeconds,
                        new DateTimeOffset(DateTime.SpecifyKind(finishedAt, DateTimeKind.Utc)).ToUnixTimeSeconds());
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or DbUpdateException or Npgsql.NpgsqlException)
        {
            // the metric keeps the last known value, a scrape must not fail
        }

        return ReadLocked(() => _lastSessionFinishedSeconds);
    }

    private T ReadLocked<T>(Func<T> read)
    {
        lock (_lock)
        {
            return read();
        }
    }

    private static KeyValuePair<string, object?> Source(string source) => new("source", source);

    private static string ReasonName(PageFailure reason) => reason switch
    {
        PageFailure.Blocked => "blocked",
        PageFailure.TooLarge => "too_large",
        PageFailure.ParseFailed => "parse_failed",
        PageFailure.Unreachable => "unreachable",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    private static string ResultName(SessionResult result) => result switch
    {
        SessionResult.Saved => "saved",
        SessionResult.NothingNew => "nothing_new",
        SessionResult.EmptyPage => "empty_page",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
    };
}
