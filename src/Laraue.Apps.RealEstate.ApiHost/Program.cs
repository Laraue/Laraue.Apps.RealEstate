using Laraue.Apps.RealEstate.ApiHost;
using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.AppServices.TransportStops;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Storage;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var services = builder.Services;

services.AddControllers().AddStrictJsonNumbers();
services.AddEndpointsApiExplorer();
services.AddOpenApi();
services.AddHealthChecks();

services.AddDbContext<AdvertisementsDbContext>(s =>
    // the flat list loads the photos and the metro stops of each flat: in one query they multiply each other's rows
    s.UseNpgsql(
            builder.Configuration.GetConnectionString("Postgre"),
            npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
        .UseSnakeCaseNamingConvention());

services.AddScoped<IHousesStorage, HousesService>();
services.AddScoped<IAdvertisementService, AdvertisementService>();
services.AddSingleton<IMetroStationsStorage, MetroStationsStorage>();
services.AddSingleton<IAdvertisementStatsService, AdvertisementStatsService>();

builder.Logging.ClearProviders().AddJsonConsole();

builder.Services
    .AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

// Build the app
var app = builder.Build();

app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("Advertisements API")
            .WithTheme(ScalarTheme.Purple)
            .WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Axios);
    });
}

var origins = builder
    .Configuration
    .GetRequiredSection("Cors:Hosts")
    .Get<string[]>();

app.UseCors(corsPolicyBuilder =>
    corsPolicyBuilder.WithOrigins(origins)
        .AllowCredentials()
        .AllowAnyMethod()
        .AllowAnyHeader());

using var scope = app.Services.CreateScope();
var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();
await dbContext.Database.MigrateAsync();

app.MapHealthChecks("/_health");
app.MapPrometheusScrapingEndpoint("/_metrics");

app.Run();