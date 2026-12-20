using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Core.DateTime.Services.Impl;
using Microsoft.Extensions.DependencyInjection;

namespace Laraue.Apps.RealEstate.UnitTests.SsGe;

public class CrawlerMetricsProxyTrafficTests
{
    [Fact]
    public void ProxyTraffic_ShouldCountBytesByDirection()
    {
        var services = new ServiceCollection().AddMetrics().BuildServiceProvider();
        using var metrics = new CrawlerMetrics(
            services.GetRequiredService<IMeterFactory>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());
        var seen = new Dictionary<string, long>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == CrawlerMetrics.MeterName && instrument.Name == "crawler.proxy.traffic")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var key = string.Join(",", tags.ToArray().Select(t => $"{t.Key}={t.Value}").Order());
            seen[key] = seen.GetValueOrDefault(key) + value;
        });
        listener.Start();

        metrics.ProxyTraffic("ss.ge", "received", 40_000);
        metrics.ProxyTraffic("ss.ge", "received", 3_000);
        metrics.ProxyTraffic("ss.ge", "sent", 700);

        Assert.Equal(43_000, seen["direction=received,source=ss.ge"]);
        Assert.Equal(700, seen["direction=sent,source=ss.ge"]);
    }
}
