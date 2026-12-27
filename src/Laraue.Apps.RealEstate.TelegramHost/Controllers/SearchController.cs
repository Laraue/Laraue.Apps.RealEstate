using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Telegram.NET.Abstractions.Request;
using Laraue.Telegram.NET.Core.Routing;
using Laraue.Telegram.NET.Core.Routing.Attributes;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.TelegramHost.Controllers;

public class SearchController(IBotScreens screens) : TelegramController
{
    [TelegramMessageRoute(BotRoutes.StartWithPayload, ChatType.Private)]
    public Task StartAsync(Request request, CancellationToken ct)
    {
        return screens.ShowRoomsAsync(request.ToNewMessage(), withWelcome: true, ct);
    }

    [TelegramMessageRoute(BotRoutes.SearchCommand, ChatType.Private)]
    public Task SearchAsync(Request request, CancellationToken ct)
    {
        return screens.ShowRoomsAsync(request.ToNewMessage(), withWelcome: false, ct);
    }

    /// <summary>
    /// The button is under the found flats, a new message keeps them.
    /// </summary>
    [TelegramCallbackRoute(BotRoutes.Rooms)]
    public Task ChangeSearchAsync(Request request, CancellationToken ct)
    {
        return screens.ShowRoomsAsync(request.ToNewMessage(), withWelcome: false, ct);
    }

    [TelegramCallbackRoute(BotRoutes.Budget)]
    public Task ChooseBudgetAsync([FromPath] int rooms, Request request, CancellationToken ct)
    {
        return screens.ShowBudgetAsync(request.ToSameMessage(), rooms, ct);
    }

    [TelegramCallbackRoute(BotRoutes.Results)]
    public Task ShowResultsAsync([FromPath] int rooms, [FromPath] int budget, Request request, CancellationToken ct)
    {
        return screens.ShowResultsAsync(request.ToSameMessage(), rooms, budget, ct);
    }

    [OtherTextRoute]
    public Task ShowHintAsync(Request request, CancellationToken ct)
    {
        return screens.ShowHintAsync(request.ToNewMessage(), ct);
    }
}
