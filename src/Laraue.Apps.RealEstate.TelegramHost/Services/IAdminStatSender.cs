namespace Laraue.Apps.RealEstate.TelegramHost.Services;

public interface IAdminStatSender
{
    Task SendAsync(long telegramId, CancellationToken ct = default);
}
