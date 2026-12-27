using System.Net;
using Laraue.Apps.RealEstate.Contracts.Extensions;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot.Exceptions;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public sealed class NewFlatsNotifier(
    AdvertisementsDbContext dbContext,
    IFlatSearchService searchService,
    IBotScreens screens,
    IDateTimeProvider dateTimeProvider,
    IOptions<NotificationOptions> options,
    BotMetrics metrics,
    ILogger<NewFlatsNotifier> logger)
    : INewFlatsNotifier
{
    public async Task NotifyAsync(CancellationToken cancellationToken = default)
    {
        var now = dateTimeProvider.UtcNow;
        var sinceSendTime = now.ToTbilisiDateTime().TimeOfDay - options.Value.SendAt.ToTimeSpan();
        if (sinceSendTime < TimeSpan.Zero)
        {
            return;
        }

        var sendTime = now - sinceSendTime;

        // who turned the notifications on after the time to send waits for the next day
        var users = await dbContext.FlatSearches
            .Where(x => x.NotificationsSince < sendTime && (x.NotifiedAt == null || x.NotifiedAt < sendTime))
            .OrderBy(x => x.UserId)
            .Select(x => new UserToNotify(x.UserId, x.User!.TelegramId, x.User.TelegramLanguageCode))
            .ToArrayAsync(cancellationToken);

        var sentCount = 0;

        foreach (var user in users)
        {
            try
            {
                var isSent = await NotifyUserAsync(user, sendTime, cancellationToken);
                metrics.UserChecked(isSent ? NotificationResult.Sent : NotificationResult.NothingNew);

                if (isSent)
                {
                    sentCount++;
                    await Task.Delay(options.Value.MessageDelay, cancellationToken);
                }
            }
            catch (ApiRequestException e) when (e.ErrorCode == (int)HttpStatusCode.Forbidden)
            {
                metrics.UserChecked(NotificationResult.Blocked);
                logger.LogInformation("The user {UserId} blocked the bot, their notifications are turned off", user.UserId);
                await searchService.SetNotificationsAsync(user.UserId, isEnabled: false, cancellationToken);
            }
            catch (ApiRequestException e) when (e.ErrorCode == (int)HttpStatusCode.BadRequest)
            {
                metrics.UserChecked(NotificationResult.Failed);
                logger.LogError(e, "Telegram did not take the message for the user {UserId}", user.UserId);
            }
            catch (RequestException e)
            {
                metrics.UserChecked(NotificationResult.Failed);
                // too many messages, a wrong token or no connection: the others would fail as well, the next run
                // continues with them
                logger.LogError(e, "Telegram does not take messages now, stopped at the user {UserId}", user.UserId);
                break;
            }
        }

        if (users.Length > 0)
        {
            logger.LogInformation("{SentCount} of {UsersCount} users are told about new flats", sentCount, users.Length);
        }
    }

    /// <returns>Whether there was something to send.</returns>
    private async Task<bool> NotifyUserAsync(
        UserToNotify user,
        DateTime sendTime,
        CancellationToken cancellationToken)
    {
        // Saved before sending: when it is not known whether a message was delivered, a day without one is better than
        // a second one. The flats are not lost, they come the next day. Checks the search again: the user could have
        // changed it while the others were notified.
        var isUpdated = await dbContext.FlatSearches
            .Where(x => x.UserId == user.UserId && x.NotificationsSince < sendTime)
            .ExecuteUpdateAsync(
                x => x.SetProperty(y => y.NotifiedAt, dateTimeProvider.UtcNow),
                cancellationToken);

        var search = isUpdated == 0 ? null : await searchService.FindAsync(user.UserId, cancellationToken);
        if (search?.NotificationsSince is null)
        {
            return false;
        }

        var flats = await searchService.FindNewFlatsAsync(search, search.NotificationsSince.Value, cancellationToken);
        if (flats.Count == 0)
        {
            return false;
        }

        await screens.ShowNewFlatsAsync(
            new BotReply(user.UserId, user.TelegramId, user.LanguageCode.ToBotLanguage(), MessageId: null),
            search,
            flats,
            cancellationToken);
        await searchService.RememberAsSentAsync(user.UserId, flats, cancellationToken);

        return true;
    }

    private sealed record UserToNotify(Guid UserId, long TelegramId, string? LanguageCode);
}
