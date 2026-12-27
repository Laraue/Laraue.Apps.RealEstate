using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Telegram.NET.Authentication.Services;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.TelegramHost.Services;

public class TelegramUserQueryService(AdvertisementsDbContext context, IDateTimeProvider dateTimeProvider)
    : ITelegramUserQueryService<Guid>
{
    public Task<TelegramUserId<Guid>?> FindUserIdAsync(long telegramId, CancellationToken cancellationToken = default)
    {
        return context.Users
            .Where(x => x.TelegramId == telegramId)
            .Select(x => new TelegramUserId<Guid>(x.Id))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid> CreateAsync(TelegramData telegramData, CancellationToken cancellationToken = default)
    {
        var user = new User
        {
            TelegramId = telegramData.Id,
            TelegramUserName = telegramData.Username,
            TelegramLanguageCode = telegramData.LanguageCode,
            CreatedAt = dateTimeProvider.UtcNow,
        };

        context.Users.Add(user);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            // after a failure the bot uses the user that already exists, a tracked new one would be inserted by a later save
            context.Entry(user).State = EntityState.Detached;
        }

        return user.Id;
    }

    /// <summary>
    /// Keeps the language up to date: a notification has no update from the user to take it from.
    /// </summary>
    public Task UpdateAsync(Guid userId, TelegramData telegramData, CancellationToken cancellationToken = default)
    {
        return context.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(
                x => x
                    .SetProperty(y => y.TelegramUserName, telegramData.Username)
                    .SetProperty(y => y.TelegramLanguageCode, telegramData.LanguageCode),
                cancellationToken);
    }
}
