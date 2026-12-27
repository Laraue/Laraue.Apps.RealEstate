using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

[IntegrationTest]
public sealed class BotProfileUpdaterTests : BotTestBase
{
    private const int FieldsCount = 4;

    [Fact]
    public async Task Apply_ShouldSetEveryText_WhenBotStartsForTheFirstTime()
    {
        await ApplyAsync(BotProfileTexts.All);

        Assert.Equal(BotProfileTexts.All.Count * FieldsCount, Host.Requests().Source.Count);
        Assert.Equal(
            BotProfileTexts.All.Select(x => (x.LanguageCode, x.Name)),
            Host.Requests().OfType<SetMyNameRequest>().Select(x => (x.LanguageCode ?? "", x.Name ?? "")));

        var commands = Host.Requests().OfType<SetMyCommandsRequest>().Single(x => x.LanguageCode == "ru").Commands;
        Assert.Equal(
            [("search", "Найти квартиру"), ("notifications", "Уведомления о новых квартирах")],
            commands.Select(x => (x.Command, x.Description)));
    }

    [Fact]
    public async Task Apply_ShouldMakeNoRequests_WhenNothingChanged()
    {
        await ApplyAsync(BotProfileTexts.All);
        var requestsCount = Host.Requests().Source.Count;

        await ApplyAsync(BotProfileTexts.All);

        Assert.Equal(requestsCount, Host.Requests().Source.Count);
    }

    [Fact]
    public async Task Apply_ShouldSetOnlyTheChangedText_WhenOneIsEdited()
    {
        await ApplyAsync(BotProfileTexts.All);
        var requestsCount = Host.Requests().Source.Count;

        await ApplyAsync(BotProfileTexts.All
            .Select(x => x.LanguageCode == "ru" ? x with { Name = "Новое имя" } : x)
            .ToArray());

        Assert.Equal(requestsCount + 1, Host.Requests().Source.Count);
        Assert.Equal("Новое имя", Host.Requests().Last<SetMyNameRequest>().Name);
    }

    [Fact]
    public async Task Apply_ShouldWaitAndGoOn_WhenTelegramAsksToRetrySoon()
    {
        Host.SetNextResults(null, TooManyRequests(retryAfter: 1));

        await ApplyAsync(BotProfileTexts.All);

        Assert.Equal(BotProfileTexts.All.Count * FieldsCount + 1, Host.Requests().Source.Count);
    }

    [Fact]
    public async Task Service_ShouldNotFailAndGoOnFromThereNextTime_WhenTelegramRefuses()
    {
        Host.SetNextResults(null, TooManyRequests(retryAfter: 3600));

        await StartServiceAsync(isOn: true);

        var state = await DbContext.BotProfileStates.AsNoTracking().SingleAsync();
        Assert.Equal(BotProfileTexts.All[0].Name, state.Name);
        Assert.Null(state.ShortDescription);

        await StartServiceAsync(isOn: true);

        // the accepted name is not sent again, the refused text is
        Assert.Equal(BotProfileTexts.All.Count * FieldsCount + 1, Host.Requests().Source.Count);
    }

    [Fact]
    public async Task Service_ShouldLeaveTheBotAlone_WhenItIsOff()
    {
        await StartServiceAsync(isOn: false);

        Assert.Empty(Host.Requests().Source);
    }

    private static ApiRequestException TooManyRequests(int retryAfter)
    {
        return new ApiRequestException("Too Many Requests", 429, new ResponseParameters { RetryAfter = retryAfter });
    }

    private async Task ApplyAsync(IReadOnlyList<BotProfileTexts> profiles)
    {
        using var scope = Host.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IBotProfileUpdater>().ApplyAsync(profiles);
    }

    private async Task StartServiceAsync(bool isOn)
    {
        using var scope = Host.CreateScope();
        using var service = new BotProfileService(
            scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new BotProfileOptions { Apply = isOn, MaxRetryAfter = TimeSpan.FromSeconds(5) }),
            NullLogger<BotProfileService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;
    }
}
