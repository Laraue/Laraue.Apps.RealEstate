using System.Net;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;

/// <summary>
/// The last set texts are kept in <see cref="BotProfileState"/>: a restart with nothing changed makes no calls to
/// Telegram, which limits these methods strictly. Each field is saved right after Telegram accepted it, so after a failure
/// the next start goes on from there.
/// </summary>
public sealed class BotProfileUpdater(
    ITelegramBotClient client,
    AdvertisementsDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IOptions<BotProfileOptions> options)
    : IBotProfileUpdater
{
    public async Task ApplyAsync(
        IReadOnlyList<BotProfileTexts> profiles,
        CancellationToken cancellationToken = default)
    {
        var states = await dbContext.BotProfileStates.ToDictionaryAsync(x => x.LanguageCode, cancellationToken);

        foreach (var texts in profiles)
        {
            var language = texts.LanguageCode;
            if (!states.TryGetValue(language, out var state))
            {
                state = new BotProfileState { LanguageCode = language };
                dbContext.BotProfileStates.Add(state);
            }

            if (state.Name != texts.Name)
            {
                await CallAsync(() => client.SetMyName(texts.Name, language, cancellationToken), cancellationToken);
                state.Name = texts.Name;
                await SaveAsync(state, cancellationToken);
            }

            if (state.ShortDescription != texts.ShortDescription)
            {
                await CallAsync(
                    () => client.SetMyShortDescription(texts.ShortDescription, language, cancellationToken),
                    cancellationToken);
                state.ShortDescription = texts.ShortDescription;
                await SaveAsync(state, cancellationToken);
            }

            if (state.Description != texts.Description)
            {
                await CallAsync(
                    () => client.SetMyDescription(texts.Description, language, cancellationToken),
                    cancellationToken);
                state.Description = texts.Description;
                await SaveAsync(state, cancellationToken);
            }

            if (state.Commands != texts.Commands)
            {
                await CallAsync(
                    () => client.SetMyCommands(
                        ToBotCommands(texts.Commands),
                        languageCode: language,
                        cancellationToken: cancellationToken),
                    cancellationToken);
                state.Commands = texts.Commands;
                await SaveAsync(state, cancellationToken);
            }
        }
    }

    private static IEnumerable<BotCommand> ToBotCommands(string commands)
    {
        return commands
            .Split('\n')
            .Select(x => x.Split(' ', 2))
            .Select(x => new BotCommand(x[0], x[1]));
    }

    private Task SaveAsync(BotProfileState state, CancellationToken cancellationToken)
    {
        state.UpdatedAt = dateTimeProvider.UtcNow;

        return dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task CallAsync(Func<Task> call, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await call();
                return;
            }
            catch (ApiRequestException e) when (e.ErrorCode == (int)HttpStatusCode.TooManyRequests
                && e.Parameters?.RetryAfter is { } seconds
                && TimeSpan.FromSeconds(seconds) <= options.Value.MaxRetryAfter)
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
            }
        }
    }
}
