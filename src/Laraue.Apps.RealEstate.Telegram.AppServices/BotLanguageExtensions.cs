namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public static class BotLanguageExtensions
{
    /// <summary>
    /// The language for a code from Telegram, such as <c>ru</c> or <c>pt-br</c>. English for a language the bot does
    /// not speak and for a user without a code.
    /// </summary>
    public static BotLanguage ToBotLanguage(this string? telegramLanguageCode)
    {
        return telegramLanguageCode?.Split('-')[0].ToLowerInvariant() switch
        {
            "ru" => BotLanguage.Russian,
            "ka" => BotLanguage.Georgian,
            _ => BotLanguage.English,
        };
    }

    /// <summary>
    /// The two-letter code Telegram and the site use for the language.
    /// </summary>
    public static string ToCode(this BotLanguage language)
    {
        return language switch
        {
            BotLanguage.English => "en",
            BotLanguage.Russian => "ru",
            BotLanguage.Georgian => "ka",
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
        };
    }
}
