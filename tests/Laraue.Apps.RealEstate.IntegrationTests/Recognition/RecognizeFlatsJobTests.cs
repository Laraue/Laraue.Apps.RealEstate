using System.Diagnostics.Metrics;
using System.Net;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Laraue.Apps.RealEstate.WorkerHost;
using Laraue.Apps.RealEstate.WorkerHost.Jobs;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Recognition;

[IntegrationTest]
public class RecognizeFlatsJobTests : TestWithDatabase, IDisposable
{
    private readonly MetricsCollector _collector = new(WorkerMetrics.MeterName);
    private readonly WorkerMetrics _metrics;

    public RecognizeFlatsJobTests()
    {
        var services = ServiceCollection.AddMetrics().BuildServiceProvider();
        _metrics = new WorkerMetrics(
            services.GetRequiredService<IMeterFactory>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());
    }

    public void Dispose()
    {
        _collector.Dispose();
        _metrics.Dispose();
    }

    /// <summary>
    /// The first byte of the "photo" is its grade, so every downloaded photo is a kitchen.
    /// </summary>
    private sealed class Recognizer : IPhotoRecognizer
    {
        public PhotoRecognition Recognize(byte[] file) => new(PhotoType.Kitchen, file[0]);
    }

    private sealed class Photos : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var name = request.RequestUri!.AbsolutePath.Trim('/');

            return Task.FromResult(name switch
            {
                "gone" => new HttpResponseMessage(HttpStatusCode.NotFound),
                "busy" => new HttpResponseMessage(HttpStatusCode.TooManyRequests),
                _ => new HttpResponseMessage { Content = new ByteArrayContent([byte.Parse(name)]) },
            });
        }
    }

    private Task RunAsync()
    {
        var job = new RecognizeFlatsJob(
            DbContext,
            new Recognizer(),
            new HttpClient(new Photos()),
            Options.Create(new RecognitionOptions
            {
                ModelPath = "",
                Threads = 1,
                RequestDelay = TimeSpan.Zero,
                UserAgent = "tests",
            }),
            new DateTimeProvider(),
            _metrics,
            NullLogger<RecognizeFlatsJob>.Instance);

        return job.ExecuteAsync(new JobState<EmptyJobData> { JobName = "test" });
    }

    private async Task AddFlatAsync(string id, params string[] photos)
    {
        await AddFlatAsync(id, condition: null, photos);
    }

    private async Task AddFlatAsync(string id, string? condition, string[] photos)
    {
        DbContext.Advertisements.Add(new Advertisement
        {
            SourceId = id,
            CityId = 1,
            Condition = condition,
            UpdatedAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc),
            LinkedImages = photos
                .Select(x => new AdvertisementImage { Image = new Image { Url = "https://photos/" + x } })
                .ToList(),
        });

        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Job_GradesPhotosAndFlat()
    {
        await AddFlatAsync("1", "4", "5", "gone");

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flat = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(4.5m, flat.RenovationRating);
        Assert.Equal(RatingConfidence.Medium, flat.RatingConfidence);
        Assert.NotNull(flat.ReadyAt);
        Assert.Equal(2, await DbContext.Images.CountAsync(x => x.PhotoType == PhotoType.Kitchen));
        Assert.Equal(1, _collector.Get("recognition.flats|result=graded"));
        Assert.Equal(2, _collector.Get("recognition.photos|result=recognized"));
        Assert.Equal(1, _collector.Get("recognition.photos|result=gone"));
    }

    [Fact]
    public async Task Job_WhenPhotoIsNotReceived_LeavesFlatForLater()
    {
        await AddFlatAsync("1", "3", "busy");
        await AddFlatAsync("2", "6");

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flats = await DbContext.Advertisements.OrderBy(x => x.SourceId).ToListAsync();
        Assert.Null(flats[0].PredictedAt);
        Assert.Equal(6m, flats[1].RenovationRating);
        Assert.Equal(1, _collector.Get("recognition.flats|result=postponed"));
        Assert.Equal(1, _collector.Get("recognition.flats|result=graded"));
        Assert.Equal(1, _collector.Get("recognition.photos|result=not_received"));
    }

    [Fact]
    public async Task Job_WhenFlatIsUnfinished_GivesNoGrade()
    {
        await AddFlatAsync("1", "White Frame", ["6"]);

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flat = await DbContext.Advertisements.SingleAsync();
        Assert.Null(flat.RenovationRating);
        Assert.NotNull(flat.ReadyAt);
        Assert.Equal(1, _collector.Get("recognition.flats|result=unfinished"));
    }

    [Fact]
    public async Task Gauges_ShouldShowWhatTheDatabaseHolds()
    {
        await AddFlatAsync("1", "4", "5");
        await AddFlatAsync("2", "White Frame", ["6"]);
        await AddFlatAsync("3", "busy");
        await RunAsync();
        DbContext.ChangeTracker.Clear();
        await DbContext.Advertisements.Where(x => x.SourceId == "3").ExecuteUpdateAsync(
            x => x.SetProperty(a => a.PredictedAt, (DateTime?)null).SetProperty(a => a.ReadyAt, (DateTime?)null));

        // flat 1 is graded, 2 is ready without a grade, 3 waits, 4 is archived
        await AddFlatAsync("4", "1");
        await DbContext.Advertisements.Where(x => x.SourceId == "4").ExecuteUpdateAsync(
            x => x.SetProperty(a => a.DeletedAt, new DateTime(2026, 01, 02, 0, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(4, _collector.Get("flats|state=all"));
        Assert.Equal(3, _collector.Get("flats|state=active"));
        Assert.Equal(1, _collector.Get("flats|state=archived"));
        Assert.Equal(2, _collector.Get("flats|state=ready"));
        Assert.Equal(1, _collector.Get("flats|state=graded"));
        Assert.Equal(1, _collector.Get("flats|state=waiting"));
        Assert.Equal(5, _collector.Get("photos"));
        Assert.True(_collector.Get("recognition.last_flat.timestamp") > 0);
    }
}
