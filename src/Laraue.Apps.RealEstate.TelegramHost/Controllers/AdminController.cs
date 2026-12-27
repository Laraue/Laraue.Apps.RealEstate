using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Laraue.Telegram.NET.Authentication.Attributes;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Routing;
using Laraue.Telegram.NET.Core.Routing.Attributes;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.TelegramHost.Controllers;

public class AdminController(IAdminStatSender sender) : TelegramController
{
    [RequiresUserRole("Admin")]
    [TelegramMessageRoute(BotRoutes.AdminCommand, ChatType.Private)]
    public Task SendAdminStatAsync(Request request, CancellationToken ct)
    {
        return sender.SendAsync(request.Update.GetUserId(), ct);
    }
}
