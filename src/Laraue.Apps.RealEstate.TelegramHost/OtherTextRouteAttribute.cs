using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Telegram.NET.Core.Routing;
using Laraue.Telegram.NET.Core.Routing.Attributes;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.TelegramHost;

/// <summary>
/// Any text in a private chat that is not a command of the bot. TelegramMessageRoute can not do it: it takes the digit
/// of "2 rooms" for a route method.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class OtherTextRouteAttribute : TelegramBaseRouteAttribute
{
    private static readonly Regex Commands = new(
        $"^({BotRoutes.StartWithPayload}|{BotRoutes.SearchCommand}|{BotRoutes.NotificationsCommand}|{BotRoutes.AdminCommand})$",
        RegexOptions.Compiled);

    public override bool TryMatch(Update update, [NotNullWhen(true)] out RequestParameters? requestParameters)
    {
        requestParameters = update.Message is { Text: { } text, Chat.Type: ChatType.Private } && !Commands.IsMatch(text)
            ? new RequestParameters()
            : null;

        return requestParameters is not null;
    }
}
