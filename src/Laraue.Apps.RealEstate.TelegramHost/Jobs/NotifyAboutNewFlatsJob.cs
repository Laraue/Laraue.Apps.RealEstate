using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Core.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.TelegramHost.Jobs;

public class NotifyAboutNewFlatsJob(INewFlatsNotifier notifier, IOptions<NotificationOptions> options) : BaseJob
{
    public override async Task<TimeSpan> ExecuteAsync(
        JobState<EmptyJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        await notifier.NotifyAsync(stoppingToken);

        return options.Value.CheckInterval;
    }
}
