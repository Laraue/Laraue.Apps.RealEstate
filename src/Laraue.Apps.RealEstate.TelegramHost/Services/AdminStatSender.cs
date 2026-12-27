using Laraue.Apps.RealEstate.Contracts.Extensions;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Utils;
using Microsoft.EntityFrameworkCore;
using System.Net;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.TelegramHost.Services;

public sealed class AdminStatSender(
    ITelegramBotClient client,
    AdvertisementsDbContext dbContext,
    IHealthChecker healthChecker,
    IDateTimeProvider dateTimeProvider)
    : IAdminStatSender
{
    public async Task SendAsync(long telegramId, CancellationToken ct = default)
    {
        var health = await healthChecker.CheckHealthAsync();
        var stat = await GetStatAsync(ct);

        var message = new TelegramMessageBuilder()
            .AppendRow("<b>Admin stat</b>")
            .AppendRow()
            .AppendRow($"Worker is live: <b>{health.IsReady}</b>");

        if (health.Error is not null)
        {
            message.AppendRow(WebUtility.HtmlEncode(health.Error));
        }

        message
            .AppendRow()
            .AppendRow($"Users: <b>{stat.UsersCount}</b>")
            .AppendRow($"With a search: <b>{stat.SearchesCount}</b>")
            .AppendRow($"With notifications: <b>{stat.NotifiedUsersCount}</b>")
            .AppendRow()
            .AppendRow("Updated for 24h:")
            .AppendRows(stat.DailyCrawlingStats.Select(x => $"<b>{x.Source}</b> - {x.AdvertisementsCount} advs"))
            .AppendRow()
            .AppendRow("Last crawling sessions:")
            .AppendRows(stat.LastCrawlingSessions.Select(x =>
                $"<b>{x.Id}</b>. {x.StartedAt.ToHumanReadableString()} - {x.FinishedAt.ToHumanReadableString()}, "
                + $"{x.Source:G}, {x.AdvertisementsCount} advs"));

        await client.SendTextMessageAsync(telegramId, message, ParseMode.Html, cancellationToken: ct);
    }

    private async Task<AdminStatDto> GetStatAsync(CancellationToken ct)
    {
        var dayAgo = dateTimeProvider.UtcNow.AddDays(-1);

        var usersCount = await dbContext.Users.CountAsync(ct);
        var searchesCount = await dbContext.FlatSearches.CountAsync(ct);
        var notifiedUsersCount = await dbContext.FlatSearches.CountAsync(x => x.NotificationsSince != null, ct);

        var dailyStats = await dbContext.Advertisements
            .Where(x => x.UpdatedAt >= dayAgo)
            .GroupBy(x => x.SourceType)
            .Select(x => new DailyCrawlingStatDto(x.Key, x.Count()))
            .ToListAsync(ct);

        var sessions = await dbContext.CrawlingSessions
            .OrderByDescending(x => x.Id)
            .Take(5)
            .Select(x => new CrawlingSessionDto(
                x.Id,
                x.StartedAt,
                x.FinishedAt,
                x.AdvertisementSource,
                dbContext.CrawlingSessionAdvertisements.Count(y => y.CrawlingSessionId == x.Id)))
            .ToListAsync(ct);

        return new AdminStatDto(usersCount, searchesCount, notifiedUsersCount, sessions, dailyStats);
    }
}
