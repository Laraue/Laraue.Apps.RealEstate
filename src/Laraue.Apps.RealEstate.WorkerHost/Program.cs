using Laraue.Apps.RealEstate.AppServices.Duplicates;
using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Storage;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.WorkerHost;
using Laraue.Apps.RealEstate.WorkerHost.Jobs;
using Laraue.Core.DataAccess.Linq2DB.Extensions;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting;
using Laraue.Core.Extensions.Hosting.EfCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();
var services = builder.Services;

// Configure system services
services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
services.AddSingleton<WorkerMetrics>();

// Configure database
services.AddDbContext<AdvertisementsDbContext>(s =>
    s.UseNpgsql(
            builder.Configuration.GetConnectionString("Postgre"),
            npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
        .UseSnakeCaseNamingConvention());

services.AddScoped<IJobsDbContext>(sp => sp.GetRequiredService<AdvertisementsDbContext>());
services.AddScoped<IHousesStorage, HousesService>();

services.AddLinq2Db();

// Configure advertisements sending if is set
if (builder.Configuration.GetSection("Telegram").GetChildren().Any())
{
    services.AddOptions<AdvertisementsSenderOptions>();
    services.Configure<AdvertisementsSenderOptions>(builder.Configuration.GetRequiredSection("Telegram"));

    services.AddSingleton<ITelegramBotClient>(
        sp => new TelegramBotClient(
            sp.GetRequiredService<IOptions<AdvertisementsSenderOptions>>().Value.Token));

    services.AddScoped<IAdvertisementsTelegramSender, AdvertisementsTelegramSender>();
    
    services.AddBackgroundJob<SendPublicAdvertisementsJob, SendPublicAdvertisementsJobContext>("SendPublicAdvertisementsJob");
    services.AddBackgroundJob<SendSelectionsAdvertisementsJob, EmptyJobData>("SendSelectionsAdvertisementsJob");
}

services.AddScoped<IAdvertisementService, AdvertisementService>();
        
services.AddScoped<IPublicAdvertisementsPicker, PublicAdvertisementsPicker>();

// Configure recognition
// a missing delay would be zero and the photos would be downloaded without pauses
services.AddOptions<RecognitionOptions>()
    .Bind(builder.Configuration.GetRequiredSection("Recognition"))
    .Validate(
        // the model is loaded by the first photo, so a wrong path is found here and not in the middle of the night
        o => File.Exists(o.ModelPath)
            && !string.IsNullOrEmpty(o.UserAgent)
            && o.Threads > 0
            && o.RequestDelay > TimeSpan.Zero,
        "Every setting of Recognition is required")
    .ValidateOnStart();
services.AddSingleton<IPhotoRecognizer, PhotoRecognizer>();

// Configure text recognition
services.AddOptions<TextRecognitionOptions>()
    .Bind(builder.Configuration.GetRequiredSection("TextRecognition"))
    .Validate(
        o => File.Exists(o.ModelPath) && o.Version > 0 && o.Threads > 0,
        "Every setting of TextRecognition is required, and the model file must exist")
    .ValidateOnStart();
services.AddSingleton<IDescriptionTagger, DescriptionTagger>();
// a job does not get the client registered for its own type, so the settings belong to PhotoClient
services.AddHttpClient<PhotoClient>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<RecognitionOptions>>().Value;
    client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    client.Timeout = TimeSpan.FromSeconds(30);
});
services.AddBackgroundJob<RecognizeFlatsJob, EmptyJobData>("RecognizeFlatsJob");
services.AddBackgroundJob<FingerprintPhotosJob, FingerprintPhotosJobData>("FingerprintPhotosJob");

services.AddScoped<IDuplicateService, DuplicateService>();
services.AddScoped<IValueScoreService, ValueScoreService>();
services.AddBackgroundJob<RecalculateValueScoresJob, EmptyJobData>("RecalculateValueScoresJob");

services.AddBackgroundJob<CleanUnavailableLinksJob, EmptyJobData>("CleanUnavailableLinksJob");
services.AddHttpClient<CleanUnavailableLinksJob>();

services.AddBackgroundJob<ArchiveAdvertisementsWithoutImagesJob, EmptyJobData>("ArchiveAdvertisementsWithoutImagesJob");

services.AddControllers();
services.AddHealthChecks();

services
    .AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter(WorkerMetrics.MeterName)
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

// Build the app
var app = builder.Build();

app.Services.UseLinq2Db();
app.MapControllers();
app.MapHealthChecks("/_health");
app.MapPrometheusScrapingEndpoint("/_metrics");

using var scope = app.Services.CreateScope();
var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();
await dbContext.Database.MigrateAsync();

app.Run();