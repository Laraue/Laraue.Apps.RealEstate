using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core.Extensions;

namespace Laraue.Apps.RealEstate.TelegramHost;

public sealed class Request : TelegramRequestContext<Guid>
{
    /// <summary>
    /// Answer with a new message.
    /// </summary>
    public BotReply ToNewMessage() => ToReply(messageId: null);

    /// <summary>
    /// Answer by changing the message whose button was tapped.
    /// </summary>
    public BotReply ToSameMessage() => ToReply(Update.CallbackQuery.GetMessageId());

    private BotReply ToReply(int? messageId)
    {
        return new BotReply(
            GetUserIdOrThrow(),
            Update.GetUserId(),
            Update.GetUser()?.LanguageCode.ToBotLanguage() ?? BotLanguage.English,
            messageId);
    }
}
