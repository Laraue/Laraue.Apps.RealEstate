using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Laraue.Apps.RealEstate.TelegramHost;
using Laraue.Apps.RealEstate.TelegramHost.Jobs;
using Laraue.Apps.RealEstate.TelegramHost.Services;
using Laraue.Core.DataAccess.Linq2DB.Extensions;
using Laraue.Core.Extensions.Hosting;
using Laraue.Core.Extensions.Hosting.EfCore;
using Laraue.Telegram.NET.Authentication.Services;
using Laraue.Telegram.NET.Core;
using Laraue.Telegram.NET.Core.Extensions;
using Laraue.Telegram.NET.Core.Telemetry;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();

builder.Services.AddOptions<TelegramNetOptions>()
    .Bind(builder.Configuration.GetRequiredSection("Telegram"))
    .Validate(
        o => !string.IsNullOrEmpty(o.Token)
            && o.LongPoolingBatchSize > 0
            && o.LongPoolingInterval > 0
            && o.TelegramUpdatesMaxParallel > 0
            && o.TelegramUpdatesPoolInterval > 0,
        "Every setting of Telegram is required")
    .ValidateOnStart();
builder.Services.Configure<RoleUsers>(builder.Configuration.GetSection("Telegram:Groups"));
builder.Services.Configure<HealthOptions>(builder.Configuration.GetSection("Health"));

builder.Services.AddOptions<NotificationOptions>()
    .Bind(builder.Configuration.GetRequiredSection("Notifications"))
    .Validate(
        o => o.SendAt > TimeOnly.MinValue && o.CheckInterval > TimeSpan.Zero && o.MessageDelay > TimeSpan.Zero,
        "Every setting of Notifications is required")
    .ValidateOnStart();

builder.Services.AddOptions<BotProfileOptions>()
    .Bind(builder.Configuration.GetRequiredSection("BotProfile"))
    .Validate(o => o.MaxRetryAfter > TimeSpan.Zero, "Every setting of BotProfile is required")
    .ValidateOnStart();

builder.Services.AddDbContext<AdvertisementsDbContext>(s =>
    s.UseNpgsql(
            builder.Configuration.GetConnectionString("Postgre"),
            npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
        .UseSnakeCaseNamingConvention());
builder.Services.AddLinq2Db();

builder.Services.AddBot();

builder.Services.AddScoped<IJobsDbContext>(sp => sp.GetRequiredService<AdvertisementsDbContext>());
builder.Services.AddBackgroundJob<NotifyAboutNewFlatsJob, EmptyJobData>("NotifyAboutNewFlatsJob");
builder.Services.AddHostedService<BotProfileService>();

builder.Services.AddHealthChecks();
builder.Services
    .AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter(BotMetrics.MeterName, LaraueTelegramTelemetry.SourceName)
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();

app.Services.UseLinq2Db();
app.MapTelegramRequests();
app.MapHealthChecks("/_health");
app.MapPrometheusScrapingEndpoint("/_metrics");

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();
    await dbContext.Database.MigrateAsync();
}

// a singleton is created by its first user, the number of users has to be there from the start
app.Services.GetRequiredService<BotMetrics>();

app.Run();
