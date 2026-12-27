using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Telegram.NET.Core.Routing;
using Laraue.Telegram.NET.Core.Routing.Attributes;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.TelegramHost.Controllers;

public class NotificationsController(IBotScreens screens) : TelegramController
{
    [TelegramMessageRoute(BotRoutes.NotificationsCommand, ChatType.Private)]
    public Task ShowAsync(Request request, CancellationToken ct)
    {
        return screens.ShowNotificationsAsync(request.ToNewMessage(), ct);
    }

    /// <summary>
    /// The button is under the found flats, a new message keeps them.
    /// </summary>
    [TelegramCallbackRoute(BotRoutes.Notify)]
    public Task TurnOnFromResultsAsync(Request request, CancellationToken ct)
    {
        return screens.SetNotificationsAsync(request.ToNewMessage(), isEnabled: true, ct);
    }

    /// <summary>
    /// The button is under the new flats, a new message keeps them.
    /// </summary>
    [TelegramCallbackRoute(BotRoutes.StopNotify)]
    public Task TurnOffFromNewFlatsAsync(Request request, CancellationToken ct)
    {
        return screens.SetNotificationsAsync(request.ToNewMessage(), isEnabled: false, ct);
    }

    [TelegramCallbackRoute(BotRoutes.NotificationsOn)]
    public Task TurnOnAsync(Request request, CancellationToken ct)
    {
        return screens.SetNotificationsAsync(request.ToSameMessage(), isEnabled: true, ct);
    }

    [TelegramCallbackRoute(BotRoutes.NotificationsOff)]
    public Task TurnOffAsync(Request request, CancellationToken ct)
    {
        return screens.SetNotificationsAsync(request.ToSameMessage(), isEnabled: false, ct);
    }
}
