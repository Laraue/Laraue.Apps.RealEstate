using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Utils;
using Laraue.Telegram.NET.Interceptors.Services;
using Telegram.Bot;

namespace Laraue.Apps.RealEstate.TelegramHost.Services.Interceptors.Selection;

public abstract class BaseRequestInterceptor<TInput> : BaseRequestInterceptor<Guid, TInput>
{
    private readonly TelegramRequestContext<Guid> _requestContext;
    private readonly ITelegramBotClient _client;
    
    protected BaseRequestInterceptor(
        TelegramRequestContext<Guid> requestContext,
        IInterceptorState<Guid> interceptorState,
        ITelegramBotClient client)
        : base(requestContext, interceptorState)
    {
        _requestContext = requestContext;
        _client = client;
    }

    public override Task BeforeInterceptorSetAsync(EmptyContext context, CancellationToken cancellationToken = default)
    {
        return _client.SendTextMessageAsync(
            chatId: _requestContext.Update.GetUserId(),
            messageBuilder: new TelegramMessageBuilder().Append(GetBeforeSetMessage()));
    }

    protected abstract string GetBeforeSetMessage();
}