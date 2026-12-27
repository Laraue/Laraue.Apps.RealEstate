using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Telegram.NET.Authentication.Extensions;
using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Middleware;

namespace Laraue.Apps.RealEstate.TelegramHost;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// The bot itself: routes, users and screens. The database and the settings are added by the caller.
    /// </summary>
    public static IServiceCollection AddBot(this IServiceCollection services)
    {
        services.AddTelegramCore([typeof(ServiceCollectionExtensions).Assembly]);
        // a restart loses only the taps that wait in the queue, the user can tap again
        services.AddInMemoryUpdatesQueue();
        services.AddTelegramMiddleware<AutoCallbackResponseMiddleware>();
        services.AddTelegramAuthentication<Guid, TelegramUserQueryService, Request>();
        services.UseUserRolesProvider<StaticUserRoleProvider>();

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<IAdvertisementService, AdvertisementService>();
        services.AddScoped<IFlatSearchService, FlatSearchService>();
        services.AddScoped<IBotScreens, BotScreens>();
        services.AddScoped<IBotProfileUpdater, BotProfileUpdater>();
        services.AddMetrics();
        services.AddSingleton<BotMetrics>();
        services.AddScoped<INewFlatsNotifier, NewFlatsNotifier>();
        services.AddScoped<IAdminStatSender, AdminStatSender>();
        services.AddHttpClient<IHealthChecker, HealthChecker>();

        return services;
    }
}
