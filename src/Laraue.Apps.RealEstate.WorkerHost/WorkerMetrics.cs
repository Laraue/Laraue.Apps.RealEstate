using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.WorkerHost;

/// <summary>
/// What happened to a flat that the grading job took.
/// </summary>
public enum FlatResult
{
    /// <summary>The flat got a grade.</summary>
    Graded,

    /// <summary>The seller lists it as unfinished, it gets no grade by design.</summary>
    Unfinished,

    /// <summary>Photos were received but none of them showed a room.</summary>
    NoGrade,

    /// <summary>A photo was not received, the flat is tried again later.</summary>
    Postponed,
}

public enum PhotoResult
{
    Recognized,

    /// <summary>The photo no longer exists.</summary>
    Gone,

    /// <summary>The file could not be read as an image.</summary>
    NotImage,

    /// <summary>Network failure or timeout, tried again later.</summary>
    NotReceived,
}

/// <summary>
/// Metrics of the worker host: what the database holds, how grading goes, what the cleanup removes.
/// Register as a singleton.
/// </summary>
public sealed class WorkerMetrics : IDisposable
{
    public const string MeterName = "Laraue.Apps.RealEstate.Worker";

    private static readonly TimeSpan DatabaseReadInterval = TimeSpan.FromMinutes(1);

    private readonly Meter _meter;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;

    private readonly Counter<long> _flats;
    private readonly Counter<long> _photos;
    private readonly Counter<long> _fingerprints;
    private readonly Counter<long> _pauses;
    private readonly Counter<long> _texts;
    private readonly Counter<long> _textTags;
    private readonly Counter<long> _photosChecked;
    private readonly Counter<long> _photosRemoved;
    private readonly Counter<long> _flatsArchived;

    private readonly Lock _lock = new();
    private DatabaseSnapshot _snapshot = new();
    private DateTime _snapshotAt = DateTime.MinValue;

    public WorkerMetrics(
        IMeterFactory meterFactory,
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _meter = meterFactory.Create(MeterName);

        _flats = _meter.CreateCounter<long>("recognition.flats", description: "Flats taken by the grading job, by result");
        _photos = _meter.CreateCounter<long>("recognition.photos", description: "Photos taken by the grading job, by result");
        _fingerprints = _meter.CreateCounter<long>(
            "recognition.fingerprints", description: "Photos downloaded again only for a fingerprint, by result");
        _pauses = _meter.CreateCounter<long>(
            "recognition.pauses", description: "Times grading paused because photos were not received");
        _texts = _meter.CreateCounter<long>("recognition.texts", description: "Descriptions tagged by the grading job");
        _textTags = _meter.CreateCounter<long>("recognition.text_tags", description: "Descriptions tagged by the grading job, by tag found");
        _photosChecked = _meter.CreateCounter<long>("cleanup.photos_checked", description: "Old photos checked");
        _photosRemoved = _meter.CreateCounter<long>("cleanup.photos_removed", description: "Photos removed because they are gone");
        _flatsArchived = _meter.CreateCounter<long>("cleanup.flats_archived", description: "Flats archived because they have no photos");

        _meter.CreateObservableGauge("flats", () =>
        {
            var s = ReadSnapshot();

            return new[]
            {
                Flats("all", s.All),
                Flats("active", s.Active),
                Flats("archived", s.All - s.Active),
                Flats("ready", s.Ready),
                Flats("graded", s.Graded),
                Flats("waiting", s.Waiting),
                Flats("text_waiting", s.TextWaiting),
            };
        }, description: "Flats in the database by state, active ones are not archived");
        _meter.CreateObservableGauge("photos", () => ReadSnapshot().Photos, description: "Photos in the database");
        _meter.CreateObservableGauge(
            "flats.last_new.timestamp",
            () => ReadSnapshot().LastNewBySource
                .Select(x => new Measurement<long>(x.Seconds, new KeyValuePair<string, object?>("source", x.Source))),
            unit: "s",
            description: "When a flat of the source was first seen last, unix time, one value per source that has flats");
        _meter.CreateObservableGauge(
            "recognition.last_flat.timestamp",
            () => ReadSnapshot().LastGradedSeconds,
            unit: "s",
            description: "When a flat was last taken by grading, unix time, 0 if there is none");
    }

    public void FlatDone(FlatResult result)
    {
        _flats.Add(1, new KeyValuePair<string, object?>("result", result switch
        {
            FlatResult.Graded => "graded",
            FlatResult.Unfinished => "unfinished",
            FlatResult.NoGrade => "no_grade",
            FlatResult.Postponed => "postponed",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
        }));
    }

    public void PhotoDone(PhotoResult result) => _photos.Add(1, Result(result));

    public void FingerprintDone(PhotoResult result) => _fingerprints.Add(1, Result(result));

    public void TextTagged(DescriptionTags tags)
    {
        _texts.Add(1);
        foreach (var tag in Enum.GetValues<DescriptionTags>().Where(x => x != DescriptionTags.None && tags.HasFlag(x)))
        {
            _textTags.Add(1, new KeyValuePair<string, object?>("tag", tag.ToName()));
        }
    }

    public void RecognitionPaused() => _pauses.Add(1);

    public void PhotosChecked(int count) => _photosChecked.Add(count);

    public void PhotosRemoved(int count) => _photosRemoved.Add(count);

    public void FlatsArchived(int count) => _flatsArchived.Add(count);

    public void Dispose() => _meter.Dispose();

    private static KeyValuePair<string, object?> Result(PhotoResult result) => new("result", result switch
    {
        PhotoResult.Recognized => "recognized",
        PhotoResult.Gone => "gone",
        PhotoResult.NotImage => "not_image",
        PhotoResult.NotReceived => "not_received",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
    });

    private static Measurement<long> Flats(string state, long count) => new(count, new KeyValuePair<string, object?>("state", state));

    private DatabaseSnapshot ReadSnapshot()
    {
        lock (_lock)
        {
            if (_dateTimeProvider.UtcNow - _snapshotAt < DatabaseReadInterval)
            {
                return _snapshot;
            }

            _snapshotAt = _dateTimeProvider.UtcNow;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();

            var flats = dbContext.Advertisements
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    All = g.LongCount(),
                    Active = g.LongCount(x => x.DeletedAt == null),
                    Ready = g.LongCount(x => x.DeletedAt == null && x.ReadyAt != null),
                    Graded = g.LongCount(x => x.DeletedAt == null && x.RenovationRating != null),
                    Waiting = g.LongCount(x => x.DeletedAt == null && x.PredictedAt == null),
                    TextWaiting = g.LongCount(x => x.DeletedAt == null && x.TextAnalyzedAt == null),
                    LastGraded = g.Max(x => (DateTime?)x.PredictedAt),
                })
                // one row without a filter: the order only keeps EF from warning about First without OrderBy
                .OrderBy(x => x.All)
                .FirstOrDefault();

            // the sources are crawled at different paces: a site with rare sales must not hide a silent crawler of another
            var lastNew = dbContext.Advertisements
                .AsNoTracking()
                .GroupBy(x => x.SourceType)
                .Select(g => new { Source = g.Key, LastNew = g.Max(x => x.FirstTimeCrawledAt) })
                .ToList();

            var snapshot = new DatabaseSnapshot
            {
                All = flats?.All ?? 0,
                Active = flats?.Active ?? 0,
                Ready = flats?.Ready ?? 0,
                Graded = flats?.Graded ?? 0,
                Waiting = flats?.Waiting ?? 0,
                TextWaiting = flats?.TextWaiting ?? 0,
                LastNewBySource = lastNew.Select(x => new SourceTime(SourceName(x.Source), ToSeconds(x.LastNew))).ToArray(),
                LastGradedSeconds = ToSeconds(flats?.LastGraded),
                Photos = dbContext.Images.LongCount(),
            };

            lock (_lock)
            {
                _snapshot = snapshot;
            }
        }
        catch (Exception e) when (e is InvalidOperationException or DbUpdateException or Npgsql.NpgsqlException)
        {
            // the metrics keep the last known values, a scrape must not fail
        }

        lock (_lock)
        {
            return _snapshot;
        }
    }

    /// <summary>
    /// The same names as the <c>source</c> label of the crawler metrics.
    /// </summary>
    private static string SourceName(AdvertisementSource source) => source switch
    {
        AdvertisementSource.SsGe => "ss.ge",
        AdvertisementSource.TbilisiRent => "tbilisi-rent",
        _ => source.ToString().ToLowerInvariant(),
    };

    private static long ToSeconds(DateTime? time)
    {
        return time is { } value
            ? new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)).ToUnixTimeSeconds()
            : 0;
    }

    private sealed record SourceTime(string Source, long Seconds);

    private sealed record DatabaseSnapshot
    {
        public long All { get; init; }

        public long Active { get; init; }

        public long Ready { get; init; }

        public long Graded { get; init; }

        public long Waiting { get; init; }

        public long TextWaiting { get; init; }

        public long Photos { get; init; }

        public SourceTime[] LastNewBySource { get; init; } = [];

        public long LastGradedSeconds { get; init; }
    }
}
