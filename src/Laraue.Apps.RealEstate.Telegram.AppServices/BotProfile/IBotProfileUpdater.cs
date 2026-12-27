namespace Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;

public interface IBotProfileUpdater
{
    /// <summary>
    /// Set in Telegram what differs from the last time.
    /// </summary>
    Task ApplyAsync(IReadOnlyList<BotProfileTexts> profiles, CancellationToken cancellationToken = default);
}
