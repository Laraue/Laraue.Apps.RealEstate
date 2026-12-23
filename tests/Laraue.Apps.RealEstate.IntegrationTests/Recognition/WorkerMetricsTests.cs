using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.WorkerHost;
using Laraue.Core.DateTime.Services.Impl;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Recognition;

[IntegrationTest]
public class WorkerMetricsTests : TestWithDatabase
{
    private readonly ServiceProvider _services;
    private readonly WorkerMetrics _metrics;
    private readonly MeterListener _listener = new();
    private readonly Dictionary<string, long> _lastNew = new();

    public WorkerMetricsTests()
    {
        _services = ServiceCollection.AddMetrics().BuildServiceProvider();
        _metrics = new WorkerMetrics(
            _services.GetRequiredService<IMeterFactory>(),
            _services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());

        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == WorkerMetrics.MeterName && instrument.Name == "flats.last_new.timestamp")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            _lastNew[(string)tags.ToArray().Single(x => x.Key == "source").Value!] = value);
        _listener.Start();
    }

    public override void Dispose()
    {
        _listener.Dispose();
        _metrics.Dispose();
        // a meter made by the factory is disposed with the factory, otherwise it keeps reporting into the next test
        _services.Dispose();
        base.Dispose();
    }

    private async Task AddFlatAsync(AdvertisementSource source, string id, DateTime firstSeenAt)
    {
        DbContext.Advertisements.Add(new Advertisement
        {
            SourceType = source,
            SourceId = id,
            CityId = 1,
            FirstTimeCrawledAt = firstSeenAt,
            UpdatedAt = firstSeenAt,
        });

        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
    }

    private static long Unix(DateTime time) => new DateTimeOffset(time).ToUnixTimeSeconds();

    [Fact]
    public async Task LastNewFlat_ShouldBeReportedPerSource_WhenSourcesHaveFlats()
    {
        var old = new DateTime(2026, 12, 18, 21, 0, 0, DateTimeKind.Utc);
        var recent = new DateTime(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc);
        await AddFlatAsync(AdvertisementSource.TbilisiRent, "1", old.AddHours(-1));
        await AddFlatAsync(AdvertisementSource.TbilisiRent, "2", old);
        await AddFlatAsync(AdvertisementSource.SsGe, "3", recent);

        _listener.RecordObservableInstruments();

        Assert.Equal(Unix(old), _lastNew["tbilisi-rent"]);
        Assert.Equal(Unix(recent), _lastNew["ss.ge"]);
    }

    [Fact]
    public void LastNewFlat_ShouldBeEmpty_WhenThereAreNoFlats()
    {
        _listener.RecordObservableInstruments();

        Assert.Empty(_lastNew);
    }
}
