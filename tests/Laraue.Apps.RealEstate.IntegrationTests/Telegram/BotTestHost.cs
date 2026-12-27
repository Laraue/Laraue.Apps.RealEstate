using Laraue.Telegram.NET.Testing;
using Laraue.Telegram.NET.Testing.Mocks;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Laraue.Apps.RealEstate.IntegrationTests.Telegram;

public sealed class BotTestHost : TelegramTestHost
{
    private readonly Dictionary<long, Exception> _failures = [];
    private readonly Queue<Exception?> _nextResults = [];

    public BotTestHost(IServiceCollection services)
        : this(services, new TelegramBotClientMock())
    {
    }

    private BotTestHost(IServiceCollection services, TelegramBotClientMock client)
        : base(services, client)
    {
        client.OnMakingApiRequest += (_, _, _) =>
            _nextResults.TryDequeue(out var next) && next is not null ? throw next : ValueTask.CompletedTask;
        client.OnMakingApiRequest += (_, args, _) =>
            args.Request is SendMessageRequest message && _failures.TryGetValue(message.ChatId.Identifier!.Value, out var e)
                ? throw e
                : ValueTask.CompletedTask;
    }

    /// <summary>
    /// Every message to the user fails from now on.
    /// </summary>
    public void FailFor(User user, Exception exception) => _failures[user.Id] = exception;

    /// <summary>
    /// The results of the next requests of any kind, null for a request that is accepted.
    /// </summary>
    public void SetNextResults(params Exception?[] results)
    {
        _nextResults.Clear();
        foreach (var result in results)
        {
            _nextResults.Enqueue(result);
        }
    }

    public void StopFailing() => _failures.Clear();

    /// <summary>
    /// The message whose buttons the tests tap.
    /// </summary>
    public const int BotMessageId = 77;

    protected override void BeforeFirstRequest()
    {
    }

    public Task WriteAsync(User user, string text, ChatType chatType = ChatType.Private)
    {
        return SendUpdateAsync(new Update
        {
            Message = new Message { From = user, Chat = new Chat { Id = user.Id, Type = chatType }, Text = text },
        });
    }

    public Task TapAsync(User user, string callbackData)
    {
        return SendUpdateAsync(new Update
        {
            CallbackQuery = new CallbackQuery
            {
                Id = "1",
                From = user,
                Data = callbackData,
                Message = new Message
                {
                    Id = BotMessageId,
                    Chat = new Chat { Id = user.Id, Type = ChatType.Private },
                },
            },
        });
    }
}
