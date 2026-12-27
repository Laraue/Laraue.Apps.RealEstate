using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Laraue.Apps.RealEstate.TelegramHost;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Telegram.Bot.Requests;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Xunit;
using Xunit.Categories;
using TelegramUser = Telegram.Bot.Types.User;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

public abstract class BotTestBase : TestWithDatabase
{
    protected static readonly TelegramUser Alice = new() { Id = 101, FirstName = "Alice", LanguageCode = "en" };
    protected static readonly TelegramUser Boris = new() { Id = 102, FirstName = "Boris", LanguageCode = "ru" };
    protected static readonly TelegramUser Admin = new() { Id = 103, FirstName = "Admin", Username = "boss" };

    protected readonly BotTestHost Host;
    
    /// <summary>
    /// 14:00 in Tbilisi.
    /// </summary>
    protected DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    protected BotTestBase()
    {
        var time = new Mock<IDateTimeProvider>();
        time.Setup(x => x.UtcNow).Returns(() => Now);

        var health = new Mock<IHealthChecker>();
        health.Setup(x => x.CheckHealthAsync()).ReturnsAsync(new WorkerHealthResult { Error = "<down>" });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AdvertisementsDbContext>(x => x
            .UseNpgsql(ConnectionString, y => y.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .UseSnakeCaseNamingConvention());
        services.AddBot();
        services.Configure<RoleUsers>(x => x.Add("Admin", ["boss"]));
        services.AddSingleton(Options.Create(new NotificationOptions
        {
            SendAt = new TimeOnly(10, 0),
            CheckInterval = TimeSpan.FromMinutes(5),
            MessageDelay = TimeSpan.Zero,
        }));
        services.AddSingleton(Options.Create(new BotProfileOptions
        {
            Apply = true,
            MaxRetryAfter = TimeSpan.FromSeconds(5),
        }));
        services.AddSingleton(time.Object);
        services.AddSingleton(health.Object);

        Host = new BotTestHost(services);
    }

    public override void Dispose()
    {
        Host.Dispose();
        base.Dispose();
    }

    protected async Task<FlatSearch> FindSearchAsync(TelegramUser user)
    {
        return await DbContext.FlatSearches.AsNoTracking().SingleAsync(x => x.User!.TelegramId == user.Id);
    }

    protected async Task<long> AddFlatAsync(
        decimal price,
        int rooms,
        decimal score = 0.5m,
        DescriptionTags tags = DescriptionTags.None,
        DateTime? foundAt = null,
        long? duplicateOfId = null)
    {
        var flat = new Advertisement
        {
            SourceId = Guid.NewGuid().ToString(),
            CityId = 1,
            TotalPrice = price,
            RoomsCount = rooms,
            Square = 50.5m,
            FloorNumber = 3,
            TotalFloorsNumber = 9,
            District = "Сабуртало",
            RenovationRating = 4.5m,
            ValueScore = score,
            TextTags = tags,
            TextAnalyzedAt = Now,
            UpdatedAt = Now,
            ReadyAt = Now,
            FirstTimeCrawledAt = foundAt ?? Now,
            DuplicateOfId = duplicateOfId,
        };

        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        return flat.Id;
    }

    protected static InlineKeyboardButton[] GetButtons(ReplyMarkup? markup)
    {
        return Assert.IsType<InlineKeyboardMarkup>(markup).InlineKeyboard.SelectMany(x => x).ToArray();
    }

    protected static long[] GetFlatIds(string text)
    {
        return System.Text.RegularExpressions.Regex.Matches(text, @"/flat/(\d+)-")
            .Select(x => long.Parse(x.Groups[1].Value))
            .ToArray();
    }
}
