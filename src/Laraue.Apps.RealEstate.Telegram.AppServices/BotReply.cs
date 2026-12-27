namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// Where and how to answer the user.
/// </summary>
/// <param name="MessageId">The message of the bot to change, null to send a new one.</param>
public sealed record BotReply(Guid UserId, long TelegramId, BotLanguage Language, int? MessageId);
