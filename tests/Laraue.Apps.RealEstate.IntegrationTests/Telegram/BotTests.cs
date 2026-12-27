using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.TelegramHost;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Telegram.Bot.Requests;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Xunit;
using Xunit.Categories;
using TelegramUser = Telegram.Bot.Types.User;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

[IntegrationTest]
public sealed class BotTests : BotTestBase
{
    [Theory]
    [InlineData("/start", "en", "How many rooms")]
    [InlineData("/start botdirectory", "en", "How many rooms")]
    [InlineData("/start", "ru", "Сколько комнат")]
    [InlineData("/start", "ka", "რამდენი ოთახი")]
    [InlineData("/start", "de", "How many rooms")]
    public async Task Start_ShouldAskForRoomsInTheLanguageOfTheUser_WhenBotIsOpened(
        string text,
        string languageCode,
        string expected)
    {
        await Host.WriteAsync(new TelegramUser { Id = 1, FirstName = "A", LanguageCode = languageCode }, text);

        var message = Host.Requests().Single<SendMessageRequest>();
        Assert.Contains(expected, message.Text);
        Assert.Equal(
            ["/rooms/1", "/rooms/2", "/rooms/3", "/rooms/4", "/rooms/0"],
            GetButtons(message.ReplyMarkup).Select(x => x.CallbackData));
        Assert.Equal(languageCode, (await DbContext.Users.SingleAsync()).TelegramLanguageCode);
    }

    [Fact]
    public async Task Start_ShouldKeepOneUser_WhenBotIsOpenedAgain()
    {
        await Host.WriteAsync(Alice, "/start");
        await Host.WriteAsync(Alice, "/start");

        Assert.Equal(1, await DbContext.Users.CountAsync());
    }

    [Fact]
    public async Task Start_ShouldNotAnswer_WhenItIsWrittenInAGroup()
    {
        await Assert.ThrowsAsync<RouteNotFoundException>(() => Host.WriteAsync(Alice, "/start", ChatType.Group));

        Host.Requests().None<SendMessageRequest>();
    }

    [Fact]
    public async Task Rooms_ShouldAskForBudgetInTheSameMessage_WhenRoomsAreChosen()
    {
        await Host.TapAsync(Alice, "/rooms/2");

        var message = Host.Requests().Single<EditMessageTextRequest>();
        Assert.Equal(BotTestHost.BotMessageId, message.MessageId);
        Assert.Equal(
            ["Up to $50,000", "$50,000 – $80,000", "$80,000 – $120,000", "$120,000 – $200,000", "From $200,000", "Any"],
            GetButtons(message.ReplyMarkup).Select(x => x.Text));
        Assert.Equal("/rooms/2/2", GetButtons(message.ReplyMarkup)[1].CallbackData);
    }

    [Fact]
    public async Task Results_ShouldShowTheBestFittingFlats_WhenBudgetIsChosen()
    {
        var good = await AddFlatAsync(price: 60_000, rooms: 2, score: 0.7m);
        var best = await AddFlatAsync(price: 70_000, rooms: 2, score: 0.9m);
        await AddFlatAsync(price: 70_000, rooms: 3, score: 0.95m);
        await AddFlatAsync(price: 90_000, rooms: 2, score: 0.95m);
        await AddFlatAsync(price: 70_000, rooms: 2, score: 0.95m, tags: DescriptionTags.NotBuiltYet);

        await Host.TapAsync(Alice, "/rooms/2/2");

        var message = Host.Requests().Single<EditMessageTextRequest>();
        Assert.Equal([best, good], GetFlatIds(message.Text!));
        Assert.Contains("The better the renovation and the lower the price", message.Text);
        Assert.Contains("$70,000, 50.5 m²", message.Text);
        Assert.Contains("Saburtalo · 2-room · floor 3/9 · renovation 4.5/6", message.Text);
        Assert.Equal(
            "https://apartments.laraue.com/tbilisi?rooms=2&minPrice=50&maxPrice=80&utm_source=telegram",
            GetButtons(message.ReplyMarkup)[0].Url);
    }

    [Fact]
    public async Task Results_ShouldShowFiveFlatsAndRememberThem_WhenMoreFit()
    {
        for (var i = 0; i < 7; i++)
        {
            await AddFlatAsync(price: 60_000, rooms: 2, score: 0.1m * i);
        }

        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Alice, "/rooms/2/2");

        var shown = GetFlatIds(Host.Requests().Last<EditMessageTextRequest>().Text!);
        Assert.Equal(5, shown.Length);
        Assert.Equal(
            shown.Order(),
            await DbContext.SentFlats.Select(x => x.AdvertisementId).Order().ToArrayAsync());
    }

    [Fact]
    public async Task Results_ShouldHaveLargerFlats_WhenFourOrMoreRoomsAreChosen()
    {
        await AddFlatAsync(price: 60_000, rooms: 3);
        var four = await AddFlatAsync(price: 60_000, rooms: 4, score: 0.9m);
        var six = await AddFlatAsync(price: 60_000, rooms: 6, score: 0.8m);

        await Host.TapAsync(Alice, "/rooms/4/0");

        Assert.Equal([four, six], GetFlatIds(Host.Requests().Single<EditMessageTextRequest>().Text!));
    }

    [Fact]
    public async Task Results_ShouldOfferToChangeTheSearch_WhenNothingFits()
    {
        await Host.TapAsync(Boris, "/rooms/2/2");

        var message = Host.Requests().Single<EditMessageTextRequest>();
        Assert.Contains("Сейчас таких квартир нет", message.Text);
        Assert.Contains(GetButtons(message.ReplyMarkup), x => x.CallbackData == "/rooms");
    }

    [Theory]
    [InlineData("/rooms/2/99")]
    [InlineData("/rooms/9/1")]
    [InlineData("/rooms/9")]
    public async Task Buttons_ShouldStartTheSearchAgain_WhenTheirDataIsNotOffered(string callbackData)
    {
        await Host.TapAsync(Alice, callbackData);

        Assert.Contains("How many rooms", Host.Requests().Single<EditMessageTextRequest>().Text);
        Assert.False(await DbContext.FlatSearches.AnyAsync());
    }

    [Fact]
    public async Task Search_ShouldReplaceOnlyTheSearchOfItsUser_WhenItIsChanged()
    {
        await Host.TapAsync(Alice, "/rooms/1/1");
        await Host.TapAsync(Boris, "/rooms/2/2");
        await Host.TapAsync(Alice, "/rooms/3/5");

        var alice = await FindSearchAsync(Alice);
        var boris = await FindSearchAsync(Boris);
        Assert.Equal((3, 200_000m, null), (alice.RoomsCount, alice.MinPrice, alice.MaxPrice));
        Assert.Equal((2, 50_000m, 80_000m), (boris.RoomsCount, boris.MinPrice, boris.MaxPrice));
    }

    [Fact]
    public async Task Notify_ShouldTurnNotificationsOnInANewMessage_WhenTappedUnderTheResults()
    {
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Boris, "/rooms/2/2");

        await Host.TapAsync(Alice, "/notify");

        var message = Host.Requests().Single<SendMessageRequest>();
        Assert.Contains("Notifications are on", message.Text);
        Assert.Equal("/notifications/off", Assert.Single(GetButtons(message.ReplyMarkup)).CallbackData);
        Assert.Equal(Now, (await FindSearchAsync(Alice)).NotificationsSince);
        Assert.Null((await FindSearchAsync(Boris)).NotificationsSince);
    }

    [Fact]
    public async Task Notify_ShouldKeepTheFirstTime_WhenTappedTwice()
    {
        var firstTap = Now;
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Alice, "/notify");

        Now = Now.AddHours(1);
        await Host.TapAsync(Alice, "/notify");

        Assert.Equal(firstTap, (await FindSearchAsync(Alice)).NotificationsSince);
    }

    [Fact]
    public async Task Search_ShouldNotifyAboutFlatsFromNowOn_WhenItIsChangedWithNotificationsOn()
    {
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Alice, "/notify");

        Now = Now.AddDays(3);
        await Host.TapAsync(Alice, "/rooms/3/3");

        Assert.Equal(Now, (await FindSearchAsync(Alice)).NotificationsSince);
        Assert.DoesNotContain(
            GetButtons(Host.Requests().Last<EditMessageTextRequest>().ReplyMarkup),
            x => x.CallbackData == "/notify");
    }

    [Fact]
    public async Task NotificationsOff_ShouldTurnThemOffInTheSameMessage_WhenTapped()
    {
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Alice, "/notify");

        await Host.TapAsync(Alice, "/notifications/off");

        Assert.Contains("Notifications are off", Host.Requests().Last<EditMessageTextRequest>().Text);
        Assert.Null((await FindSearchAsync(Alice)).NotificationsSince);
    }

    [Fact]
    public async Task Notifications_ShouldAskForRooms_WhenThereIsNoSearch()
    {
        await Host.WriteAsync(Alice, "/notifications");

        Assert.Contains("How many rooms", Host.Requests().Single<SendMessageRequest>().Text);
    }

    [Theory]
    [InlineData("2 rooms in Vake?")]
    [InlineData("first line\nsecond line")]
    [InlineData("/unknown")]
    [InlineData("/search Vake")]
    public async Task Text_ShouldBeAnsweredWithAHint_WhenItIsNotACommand(string text)
    {
        await Host.WriteAsync(Alice, text);

        Assert.Contains("/search", Host.Requests().Single<SendMessageRequest>().Text);
    }

    [Fact]
    public async Task Admin_ShouldSendStat_WhenUserIsAdmin()
    {
        await Host.TapAsync(Alice, "/rooms/2/2");
        await Host.TapAsync(Alice, "/notify");

        await Host.WriteAsync(Admin, "/admin");

        var text = Host.Requests().Last<SendMessageRequest>().Text;
        Assert.Contains("Users: <b>2</b>", text);
        Assert.Contains("With notifications: <b>1</b>", text);
        Assert.Contains("&lt;down&gt;", text);
    }

    [Fact]
    public async Task Admin_ShouldNotAnswer_WhenUserIsNotAdmin()
    {
        await Assert.ThrowsAsync<RouteNotFoundException>(() => Host.WriteAsync(Alice, "/admin"));

        Host.Requests().None<SendMessageRequest>();
    }
}
