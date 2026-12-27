using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.TelegramHost.Services;

/// <summary>
/// Sets the profile of the bot once, when the host starts, if <see cref="BotProfileOptions.Apply"/> is on. A failure is
/// logged and does not stop the bot, the next start tries again.
/// </summary>
public sealed class BotProfileService(
    IServiceScopeFactory scopeFactory,
    IOptions<BotProfileOptions> options,
    ILogger<BotProfileService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Apply)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider
                .GetRequiredService<IBotProfileUpdater>()
                .ApplyAsync(BotProfileTexts.All, stoppingToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "The name, the descriptions and the commands of the bot are not set");
        }
    }
}
