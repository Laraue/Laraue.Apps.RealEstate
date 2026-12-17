using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Apps.RealEstate.RecognitionHost.Jobs;
using Laraue.Core.DateTime.Services.Abstractions;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting;
using Laraue.Core.Extensions.Hosting.EfCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();
var services = builder.Services;

// Configure system services
services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
services.AddScoped<IJobsDbContext>(sp => sp.GetRequiredService<AdvertisementsDbContext>());

// Configure database
services.AddDbContext<AdvertisementsDbContext>(s =>
    s.UseNpgsql(builder.Configuration.GetConnectionString("Postgre"))
        .UseSnakeCaseNamingConvention());

// Configure recognition
services.Configure<RecognitionOptions>(builder.Configuration.GetRequiredSection("Recognition"));
services.AddSingleton<IPhotoRecognizer, PhotoRecognizer>();
services.AddHttpClient<RecognizeFlatsJob>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<RecognitionOptions>>().Value;
    client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    client.Timeout = TimeSpan.FromSeconds(30);
});

services.AddBackgroundJob<RecognizeFlatsJob, EmptyJobData>("RecognizeFlatsJob");

var app = builder.Build();

using var scope = app.Services.CreateScope();
var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();
await dbContext.Database.MigrateAsync();

await app.RunAsync();
