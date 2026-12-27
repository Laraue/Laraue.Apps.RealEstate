using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Xunit;
using Xunit.Categories;
using TelegramUser = Telegram.Bot.Types.User;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

[IntegrationTest]
public sealed class NewFlatsNotifierTests : BotTestBase
{
    [Fact]
    public async Task Notify_ShouldSendOnlyNewFittingFlats_WhenTimeToSendComes()
    {
        await AddFlatAsync(price: 60_000, rooms: 2);
        await SubscribeAsync(Boris);

        Now = Now.AddHours(1);
        var good = await AddFlatAsync(price: 60_000, rooms: 2, score: 0.7m);
        var best = await AddFlatAsync(price: 70_000, rooms: 2, score: 0.9m);
        await AddFlatAsync(price: 60_000, rooms: 3);
        await AddFlatAsync(price: 60_000, rooms: 2, tags: DescriptionTags.NotBuiltYet);

        await NotifyTomorrowAsync();

        var message = Assert.Single(GetNotifications(Boris));
        Assert.Contains("Новые квартиры", message.Text);
        Assert.Equal([best, good], GetFlatIds(message.Text));
        Assert.Contains(GetButtons(message.ReplyMarkup), x => x.CallbackData == "/notify/stop");
    }

    [Fact]
    public async Task Notify_ShouldSendOneMessageADay_WhenItRunsManyTimes()
    {
        await SubscribeAsync(Alice);
        Now = Now.AddHours(1);
        var first = await AddFlatAsync(price: 60_000, rooms: 2);

        await NotifyTomorrowAsync();
        var second = await AddFlatAsync(price: 60_000, rooms: 2);
        Now = Now.AddHours(5);
        await NotifyAsync();

        Assert.Equal([first], GetFlatIds(Assert.Single(GetNotifications(Alice)).Text));

        await NotifyTomorrowAsync();

        Assert.Equal([second], GetFlatIds(GetNotifications(Alice)[^1].Text));
        Assert.Equal(2, GetNotifications(Alice).Length);
    }

    [Theory]
    [InlineData(5, 59, 0)]
    [InlineData(6, 0, 1)]
    public async Task Notify_ShouldWaitForTheTimeInTbilisi_WhenDayStarts(int hour, int minute, int expectedMessages)
    {
        await SubscribeAsync(Alice);
        await AddFlatAsync(price: 60_000, rooms: 2, foundAt: Now.AddHours(1));

        Now = Now.Date.AddDays(1).AddHours(hour).AddMinutes(minute);
        await NotifyAsync();

        Assert.Equal(expectedMessages, GetNotifications(Alice).Length);
    }

    [Fact]
    public async Task Notify_ShouldWaitForTheNextDay_WhenNotificationsAreTurnedOnAfterTheTimeToSend()
    {
        await SubscribeAsync(Alice);
        Now = Now.AddHours(1);
        await AddFlatAsync(price: 60_000, rooms: 2);

        await NotifyAsync();

        Assert.Empty(GetNotifications(Alice));
    }

    [Fact]
    public async Task Notify_ShouldNotSend_WhenThereIsNothingNewOrNotificationsAreOff()
    {
        await SubscribeAsync(Alice);
        await Host.TapAsync(Boris, "/rooms/3/2");
        Now = Now.AddHours(1);
        await AddFlatAsync(price: 60_000, rooms: 3);

        await NotifyTomorrowAsync();

        Assert.Empty(GetNotifications(Alice));
        Assert.Empty(GetNotifications(Boris));
    }

    [Fact]
    public async Task Notify_ShouldNotSendAFlat_WhenItIsAdvertisedAgain()
    {
        var oldFlat = await AddFlatAsync(price: 90_000, rooms: 2);
        await SubscribeAsync(Alice);

        // the new advertisement became the main one of the flat
        Now = Now.AddHours(1);
        var again = await AddFlatAsync(price: 60_000, rooms: 2);
        await DbContext.Advertisements
            .Where(x => x.Id == oldFlat)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DuplicateOfId, again));

        await NotifyTomorrowAsync();

        Assert.Empty(GetNotifications(Alice));
    }

    [Fact]
    public async Task Notify_ShouldNotRepeatASentFlat_WhenItsMainAdvertisementChanges()
    {
        await SubscribeAsync(Alice);
        Now = Now.AddHours(1);
        var sent = await AddFlatAsync(price: 60_000, rooms: 2);
        await NotifyTomorrowAsync();

        var newMain = await AddFlatAsync(price: 60_000, rooms: 2);
        await DbContext.Advertisements
            .Where(x => x.Id == sent)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DuplicateOfId, newMain));
        await NotifyTomorrowAsync();

        Assert.Single(GetNotifications(Alice));
    }

    [Fact]
    public async Task Notify_ShouldTurnNotificationsOffAndGoOn_WhenBotIsBlocked()
    {
        await SubscribeEveryoneWithANewFlatAsync();
        Host.FailFor(Alice, new ApiRequestException("Forbidden: bot was blocked by the user", 403));

        await NotifyTomorrowAsync();

        Assert.Null((await FindSearchAsync(Alice)).NotificationsSince);
        Assert.NotNull((await FindSearchAsync(Boris)).NotificationsSince);
        Assert.Single(GetNotifications(Boris));
    }

    [Fact]
    public async Task Notify_ShouldGoOnAndSendTheFlatsNextDay_WhenMessageIsNotTaken()
    {
        await SubscribeEveryoneWithANewFlatAsync();
        Host.FailFor(Alice, new ApiRequestException("Bad Request", 400));

        await NotifyTomorrowAsync();
        await NotifyAsync();

        Assert.Single(GetNotifications(Alice));
        Assert.Single(GetNotifications(Boris));

        Host.StopFailing();
        await NotifyTomorrowAsync();

        Assert.Equal(2, GetNotifications(Alice).Length);
        Assert.Single(GetNotifications(Boris));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Notify_ShouldStopAndContinueWithTheOthersLater_WhenTelegramDoesNotTakeMessages(bool isAnswered)
    {
        await SubscribeEveryoneWithANewFlatAsync();
        RequestException failure = isAnswered
            ? new ApiRequestException("Too Many Requests", 429)
            : new RequestException("Request timed out");
        Host.FailFor(Alice, failure);
        Host.FailFor(Boris, failure);

        await NotifyTomorrowAsync();
        Assert.Equal(1, GetNotifications(Alice).Length + GetNotifications(Boris).Length);

        Host.StopFailing();
        await NotifyAsync();

        // one message for each, the failed one is not repeated on the same day
        Assert.Single(GetNotifications(Alice));
        Assert.Single(GetNotifications(Boris));
    }

    [Fact]
    public async Task StopNotify_ShouldKeepTheMessageWithFlats_WhenTapped()
    {
        await SubscribeAsync(Alice);

        await Host.TapAsync(Alice, "/notify/stop");

        Assert.Contains("Notifications are off", Host.Requests().Last<SendMessageRequest>().Text);
        Assert.Null((await FindSearchAsync(Alice)).NotificationsSince);
    }

    private async Task SubscribeAsync(TelegramUser user)
    {
        await Host.TapAsync(user, "/rooms/2/2");
        await Host.TapAsync(user, "/notify");
    }

    private async Task SubscribeEveryoneWithANewFlatAsync()
    {
        await SubscribeAsync(Alice);
        await SubscribeAsync(Boris);
        Now = Now.AddHours(1);
        await AddFlatAsync(price: 60_000, rooms: 2);
    }

    /// <summary>
    /// Run the notifications at 11:00 of the next day in Tbilisi.
    /// </summary>
    private Task NotifyTomorrowAsync()
    {
        Now = Now.Date.AddDays(1).AddHours(7);

        return NotifyAsync();
    }

    private async Task NotifyAsync()
    {
        using var scope = Host.CreateScope();

        await scope.ServiceProvider.GetRequiredService<INewFlatsNotifier>().NotifyAsync();
    }

    /// <summary>
    /// The messages with new flats that the bot tried to send to the user.
    /// </summary>
    private SendMessageRequest[] GetNotifications(TelegramUser user)
    {
        return Host.Requests()
            .OfType<SendMessageRequest>()
            .Where(x => x.ChatId.Identifier == user.Id && x.Text.Contains("/flat/"))
            .ToArray();
    }
}
