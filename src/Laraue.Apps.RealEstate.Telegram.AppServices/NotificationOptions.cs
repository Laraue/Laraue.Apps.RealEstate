namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public sealed class NotificationOptions
{
    /// <summary>
    /// The time in Tbilisi from which the notifications of the day are sent.
    /// </summary>
    public required TimeOnly SendAt { get; init; }

    /// <summary>
    /// How often to look for users who were not notified today.
    /// </summary>
    public required TimeSpan CheckInterval { get; init; }

    /// <summary>
    /// The pause after each message: Telegram allows about 30 messages a second.
    /// </summary>
    public required TimeSpan MessageDelay { get; init; }
}
