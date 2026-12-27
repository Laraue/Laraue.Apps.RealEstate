using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public interface IBotScreens
{
    /// <summary>
    /// Ask for the number of rooms, the first step of a search.
    /// </summary>
    Task ShowRoomsAsync(BotReply reply, bool withWelcome, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ask for the budget, the second step of a search.
    /// </summary>
    Task ShowBudgetAsync(BotReply reply, int rooms, CancellationToken cancellationToken = default);

    /// <summary>
    /// Save the search and show the best flats for it.
    /// </summary>
    Task ShowResultsAsync(BotReply reply, int rooms, int budgetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Show whether the notifications are on. Without a search asks for the number of rooms.
    /// </summary>
    Task ShowNotificationsAsync(BotReply reply, CancellationToken cancellationToken = default);

    /// <summary>
    /// Turn the notifications on or off and show the result. Without a search asks for the number of rooms.
    /// </summary>
    Task SetNotificationsAsync(BotReply reply, bool isEnabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tell the user about new flats for the search.
    /// </summary>
    Task ShowNewFlatsAsync(
        BotReply reply,
        FlatSearch search,
        IReadOnlyList<AdvertisementDto> flats,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tell a user who wrote a text what to do instead.
    /// </summary>
    Task ShowHintAsync(BotReply reply, CancellationToken cancellationToken = default);
}
