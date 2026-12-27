using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot.Exceptions;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

[IntegrationTest]
public sealed class BotMetricsTests : BotTestBase
{
    [Fact]
    public async Task Metrics_ShouldCountUsersAndNotifications_WhenBotIsUsed()
    {
        var values = new Dictionary<string, long>();
        using var scope = Host.CreateScope();
        var meterFactory = scope.ServiceProvider.GetRequiredService<IMeterFactory>();

        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, x) =>
        {
            // other tests have the same meters of their own hosts
            if (instrument.Meter.Name == BotMetrics.MeterName && instrument.Meter.Scope == meterFactory)
            {
                x.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => values[$"{tags[0].Key}:{tags[0].Value}"] = value);
        listener.Start();

        await Host.WriteAsync(Admin, "/start");
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Boris, "/rooms/2/2");
        await Host.TapAsync(Alice, "/notify");
        await Host.TapAsync(Boris, "/notify");
        await AddFlatAsync(price: 60_000, rooms: 2, foundAt: Now.AddHours(1));
        Host.FailFor(Alice, new ApiRequestException("Forbidden: bot was blocked by the user", 403));

        Now = Now.AddDays(1);
        await scope.ServiceProvider.GetRequiredService<INewFlatsNotifier>().NotifyAsync();
        listener.RecordObservableInstruments();

        Assert.Equal(1, values["result:sent"]);
        Assert.Equal(1, values["result:blocked"]);
        Assert.Equal(3, values["state:all"]);
        Assert.Equal(2, values["state:with_search"]);
        Assert.Equal(1, values["state:with_notifications"]);
    }
}
