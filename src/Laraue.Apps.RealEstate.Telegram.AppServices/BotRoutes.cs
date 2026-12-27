namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// The commands of the bot and the data of its buttons.
/// </summary>
public static class BotRoutes
{
    public const string StartCommand = "/start";
    public const string SearchCommand = "/search";
    public const string NotificationsCommand = "/notifications";
    public const string AdminCommand = "/admin";

    /// <summary>
    /// The start command as a link sends it, with the text after <c>?start=</c>: a bot directory can add its name there.
    /// </summary>
    public const string StartWithPayload = StartCommand + "( .*)?";

    public const string Rooms = "/rooms";
    public const string Budget = "/rooms/{rooms}";
    public const string Results = "/rooms/{rooms}/{budget}";
    public const string Notify = "/notify";
    public const string StopNotify = "/notify/stop";
    public const string NotificationsOn = "/notifications/on";
    public const string NotificationsOff = "/notifications/off";

    public static string ForBudget(int rooms) => $"/rooms/{rooms}";

    public static string ForResults(int rooms, Budget budget) => $"/rooms/{rooms}/{budget.Id}";
}
