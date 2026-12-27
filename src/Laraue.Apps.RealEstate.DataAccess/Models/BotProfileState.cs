namespace Laraue.Apps.RealEstate.DataAccess.Models;

/// <summary>
/// What was last set in Telegram about the bot for one language, so a restart compares with this row instead of asking
/// Telegram. A field is saved only after Telegram accepted it, null means it was never set.
/// </summary>
public sealed class BotProfileState
{
    /// <summary>
    /// Two-letter language code, an empty string for the texts everyone else sees.
    /// </summary>
    public required string LanguageCode { get; init; }

    public string? Name { get; set; }

    public string? ShortDescription { get; set; }

    public string? Description { get; set; }

    /// <summary>
    /// The menu of commands, a line for each one: the command, a space and its description.
    /// </summary>
    public string? Commands { get; set; }

    public DateTime UpdatedAt { get; set; }
}
