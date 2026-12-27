using System.Globalization;
using System.Net;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Contracts.Extensions;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Utils;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public sealed class BotScreens(ITelegramBotClient client, IFlatSearchService searchService) : IBotScreens
{
    public Task ShowRoomsAsync(BotReply reply, bool withWelcome, CancellationToken cancellationToken = default)
    {
        var texts = BotTexts.For(reply.Language);
        var message = new TelegramMessageBuilder();

        if (withWelcome)
        {
            message.AppendRow(texts.Welcome).AppendRow();
        }

        message.AppendRow(texts.ChooseRooms);
        message.AddInlineKeyboardButtons(Enumerable
            .Range(1, RoomsOption.Max)
            .Select(x => InlineKeyboardButton.WithCallbackData(
                x == RoomsOption.Max ? $"{x}+" : $"{x}",
                BotRoutes.ForBudget(x))));
        message.AddInlineKeyboardButtons(
            [InlineKeyboardButton.WithCallbackData(texts.Any, BotRoutes.ForBudget(RoomsOption.Any))]);

        return ReplyAsync(reply, message, cancellationToken);
    }

    public Task ShowBudgetAsync(BotReply reply, int rooms, CancellationToken cancellationToken = default)
    {
        if (!RoomsOption.IsOffered(rooms))
        {
            return ShowRoomsAsync(reply, withWelcome: false, cancellationToken);
        }

        var texts = BotTexts.For(reply.Language);
        var message = new TelegramMessageBuilder().AppendRow(texts.ChooseBudget);

        foreach (var budgets in Budget.All.Chunk(2))
        {
            message.AddInlineKeyboardButtons(budgets.Select(x => InlineKeyboardButton.WithCallbackData(
                GetBudgetName(x, texts),
                BotRoutes.ForResults(rooms, x))));
        }

        return ReplyAsync(reply, message, cancellationToken);
    }

    public async Task ShowResultsAsync(
        BotReply reply,
        int rooms,
        int budgetId,
        CancellationToken cancellationToken = default)
    {
        var budget = Budget.Find(budgetId);
        if (budget is null || !RoomsOption.IsOffered(rooms))
        {
            await ShowRoomsAsync(reply, withWelcome: false, cancellationToken);
            return;
        }

        var search = await searchService.SaveAsync(
            reply.UserId,
            rooms == RoomsOption.Any ? null : rooms,
            budget,
            cancellationToken);
        var flats = await searchService.ShowBestFlatsAsync(search, cancellationToken);

        var texts = BotTexts.For(reply.Language);
        var message = new TelegramMessageBuilder();

        if (flats.Count == 0)
        {
            message.AppendRow(texts.NothingFound);
        }
        else
        {
            message.AppendRow($"<b>{texts.BestFlats}</b>").AppendRow(texts.BestFlatsRanking).AppendRow();
            AppendFlats(message, flats, reply.Language, texts);
        }

        message.AddInlineKeyboardButtons(
            [InlineKeyboardButton.WithUrl(texts.OpenAllOnSite, SiteLinks.ForSearch(search, reply.Language))]);

        if (search.NotificationsSince is null)
        {
            message.AddInlineKeyboardButtons(
                [InlineKeyboardButton.WithCallbackData(texts.NotifyMe, BotRoutes.Notify)]);
        }

        message.AddInlineKeyboardButtons(
            [InlineKeyboardButton.WithCallbackData(texts.ChangeSearch, BotRoutes.Rooms)]);

        await ReplyAsync(reply, message, cancellationToken);
    }

    public async Task ShowNotificationsAsync(BotReply reply, CancellationToken cancellationToken = default)
    {
        var search = await searchService.FindAsync(reply.UserId, cancellationToken);
        if (search is null)
        {
            await ShowRoomsAsync(reply, withWelcome: false, cancellationToken);
            return;
        }

        await ShowNotificationsStateAsync(reply, search.NotificationsSince is not null, cancellationToken);
    }

    public async Task SetNotificationsAsync(
        BotReply reply,
        bool isEnabled,
        CancellationToken cancellationToken = default)
    {
        if (!await searchService.SetNotificationsAsync(reply.UserId, isEnabled, cancellationToken))
        {
            await ShowRoomsAsync(reply, withWelcome: false, cancellationToken);
            return;
        }

        await ShowNotificationsStateAsync(reply, isEnabled, cancellationToken);
    }

    public Task ShowNewFlatsAsync(
        BotReply reply,
        FlatSearch search,
        IReadOnlyList<AdvertisementDto> flats,
        CancellationToken cancellationToken = default)
    {
        var texts = BotTexts.For(reply.Language);
        var message = new TelegramMessageBuilder();

        message.AppendRow($"<b>{texts.NewFlats}</b>").AppendRow();
        AppendFlats(message, flats, reply.Language, texts);
        message.AddInlineKeyboardButtons(
            [InlineKeyboardButton.WithUrl(texts.OpenAllOnSite, SiteLinks.ForSearch(search, reply.Language))]);
        message.AddInlineKeyboardButtons(
            [InlineKeyboardButton.WithCallbackData(texts.TurnOffNotifications, BotRoutes.StopNotify)]);

        return ReplyAsync(reply, message, cancellationToken);
    }

    public Task ShowHintAsync(BotReply reply, CancellationToken cancellationToken = default)
    {
        return ReplyAsync(
            reply,
            new TelegramMessageBuilder().AppendRow(BotTexts.For(reply.Language).UseButtons),
            cancellationToken);
    }

    private Task ShowNotificationsStateAsync(BotReply reply, bool isEnabled, CancellationToken cancellationToken)
    {
        var texts = BotTexts.For(reply.Language);
        var message = new TelegramMessageBuilder()
            .AppendRow(isEnabled ? texts.NotificationsAreOn : texts.NotificationsAreOff)
            .AddInlineKeyboardButtons(
            [
                isEnabled
                    ? InlineKeyboardButton.WithCallbackData(texts.TurnOff, BotRoutes.NotificationsOff)
                    : InlineKeyboardButton.WithCallbackData(texts.TurnOn, BotRoutes.NotificationsOn),
            ]);

        return ReplyAsync(reply, message, cancellationToken);
    }

    private static string GetBudgetName(Budget budget, BotTexts texts)
    {
        var from = budget.MinPrice?.ToHumanReadableCurrencyString();
        var to = budget.MaxPrice?.ToHumanReadableCurrencyString();

        return (from, to) switch
        {
            (null, null) => texts.Any,
            (null, _) => string.Format(texts.PriceUpTo, to),
            (_, null) => string.Format(texts.PriceFrom, from),
            _ => $"{from} – {to}",
        };
    }

    private static void AppendFlats(
        TelegramMessageBuilder message,
        IReadOnlyList<AdvertisementDto> flats,
        BotLanguage language,
        BotTexts texts)
    {
        for (var i = 0; i < flats.Count; i++)
        {
            AppendFlat(message, i + 1, flats[i], language, texts);
        }

        message.AppendRow($"<i>{texts.BestFlatsExplanation}</i>");
    }

    private static void AppendFlat(
        TelegramMessageBuilder message,
        int number,
        AdvertisementDto flat,
        BotLanguage language,
        BotTexts texts)
    {
        var title = $"{flat.TotalPrice.ToHumanReadableCurrencyString()}, {Format(flat.Square)} {texts.SquareMeters}";
        message.AppendRow($"{number}. <a href=\"{WebUtility.HtmlEncode(SiteLinks.ForFlat(flat, language))}\">{title}</a>");

        var details = new List<string>();

        if (!string.IsNullOrEmpty(flat.District))
        {
            details.Add(WebUtility.HtmlEncode(SiteLinks.DistrictLabel(flat.District, language)));
        }

        details.Add(flat.RoomsCount > 0 ? string.Format(texts.Rooms, flat.RoomsCount) : texts.Studio);
        details.Add(string.Format(texts.Floor, flat.FloorNumber, flat.TotalFloorsNumber));

        if (flat.RenovationRating is not null)
        {
            details.Add(string.Format(texts.Renovation, Format(flat.RenovationRating.Value)));
        }

        message.AppendRow(string.Join(" · ", details)).AppendRow();
    }

    private static string Format(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private Task ReplyAsync(BotReply reply, TelegramMessageBuilder message, CancellationToken cancellationToken)
    {
        // the preview of the first link would look like a part of the message
        var noPreview = new LinkPreviewOptions { IsDisabled = true };

        return reply.MessageId is null
            ? client.SendTextMessageAsync(
                reply.TelegramId,
                message,
                ParseMode.Html,
                linkPreviewOptions: noPreview,
                cancellationToken: cancellationToken)
            : client.EditMessageTextAsync(
                reply.TelegramId,
                reply.MessageId.Value,
                message,
                ParseMode.Html,
                linkPreviewOptions: noPreview,
                cancellationToken: cancellationToken);
    }
}
