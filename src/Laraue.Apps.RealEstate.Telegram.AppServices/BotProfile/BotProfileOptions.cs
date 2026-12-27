namespace Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;

public sealed class BotProfileOptions
{
    /// <summary>
    /// Set the name, the descriptions and the commands of the bot from <see cref="BotProfileTexts"/> when the host
    /// starts. It is off outside production: a local test bot keeps its own name.
    /// </summary>
    public required bool Apply { get; init; }

    /// <summary>
    /// The longest "retry after" of Telegram to wait for. A longer one stops the update, the next start goes on from
    /// there.
    /// </summary>
    public required TimeSpan MaxRetryAfter { get; init; }
}
