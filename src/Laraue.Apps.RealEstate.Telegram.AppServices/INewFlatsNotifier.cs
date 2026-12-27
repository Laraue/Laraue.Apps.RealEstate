namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public interface INewFlatsNotifier
{
    /// <summary>
    /// Tell the users who were not notified today about new flats for their searches. Does nothing before the time to send.
    /// </summary>
    Task NotifyAsync(CancellationToken cancellationToken = default);
}
