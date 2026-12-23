using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.CrawlingHost;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DataAccess.Linq2DB.Extensions;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting.EfCore;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();
var services = builder.Services;

// Configure system services
services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

// Configure database
services.AddDbContext<AdvertisementsDbContext>(s =>
    s.UseNpgsql(
            builder.Configuration.GetConnectionString("Postgre"),
            npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
        .UseSnakeCaseNamingConvention());

services.AddScoped<IJobsDbContext>(sp => sp.GetRequiredService<AdvertisementsDbContext>());

services.AddLinq2Db();

// Configure crawlers
services.AddCrawlers(builder.Configuration);

services.AddControllers();
services.AddHealthChecks();

services
    .AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter(CrawlerMetrics.MeterName)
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