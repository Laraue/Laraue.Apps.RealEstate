using System.Diagnostics.Metrics;
using System.Net;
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
public class FingerprintPhotosJobTests : TestWithDatabase
{
    private static readonly DateTime Now = new(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);

    private readonly WorkerMetrics _metrics;
    private readonly Photos _photos = new();
    private readonly JobState<FingerprintPhotosJobData> _state = new() { JobName = "test" };

    public FingerprintPhotosJobTests()
    {
        var services = ServiceCollection.AddMetrics().BuildServiceProvider();
        _metrics = new WorkerMetrics(
            services.GetRequiredService<IMeterFactory>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());
    }

    public override void Dispose()
    {
        _metrics.Dispose();
        base.Dispose();
    }

    private sealed class Recognizer : IPhotoRecognizer
    {
        public PhotoRecognition Recognize(byte[] file) => throw new InvalidOperationException("The model is not needed");

        public long? GetFingerprint(byte[] file) => file.Length == 0 ? null : 7;

        public void Release()
        {
        }
    }

    /// <summary>
    /// Answers by the start of the photo name, a photo is received unless it says otherwise.
    /// </summary>
    private sealed class Photos : HttpMessageHandler
    {
        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var name = request.RequestUri!.AbsolutePath.Trim('/');
            Requested.Add(name);

            return Task.FromResult(name.Split('-')[0] switch
            {
                "gone" => new HttpResponseMessage(HttpStatusCode.NotFound),
                "refused" => new HttpResponseMessage(HttpStatusCode.Forbidden),
                "busy" => new HttpResponseMessage(HttpStatusCode.TooManyRequests),
                "text" => new HttpResponseMessage { Content = new ByteArrayContent([]) },
                _ => new HttpResponseMessage { Content = new ByteArrayContent([1]) },
            });
        }
    }

    private Task<TimeSpan> RunAsync()
    {
        var job = new FingerprintPhotosJob(
            DbContext,
            new Recognizer(),
            new PhotoClient(
                new HttpClient(_photos),
                Options.Create(new RecognitionOptions
                {
                    ModelPath = "",
                    Threads = 1,
                    RequestDelay = TimeSpan.Zero,
                    UserAgent = "tests",
                }),
                NullLogger<PhotoClient>.Instance),
            _metrics,
            NullLogger<FingerprintPhotosJob>.Instance);

        return job.ExecuteAsync(_state);
    }

    private async Task AddFlatAsync(
        string id,
        decimal square,
        string[] photos,
        int floor = 3,
        int floors = 9,
        bool isGraded = true,
        bool isDeleted = false)
    {
        var flat = new Advertisement
        {
            SourceId = id,
            CityId = 1,
            Square = square,
            FloorNumber = floor,
            TotalFloorsNumber = floors,
            UpdatedAt = Now,
            PredictedAt = isGraded ? Now : null,
            DeletedAt = isDeleted ? Now : null,
        };
        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        // one by one, the order of the photos is the order of their ids
        foreach (var photo in photos)
        {
            flat.LinkedImages.Add(new AdvertisementImage { Image = new Image { Url = "https://photos/" + photo } });
            await DbContext.SaveChangesAsync();
        }

        DbContext.ChangeTracker.Clear();
    }

    private Task<long?> GetFingerprintAsync(string photo)
    {
        return DbContext.Images
            .Where(x => x.Url == "https://photos/" + photo)
            .Select(x => x.Fingerprint)
            .SingleAsync();
    }

    [Fact]
    public async Task Job_TakesOnlyFlatsThatLookLikeAnotherOne()
    {
        await AddFlatAsync("1", 57, ["a"]);
        await AddFlatAsync("2", 60, ["b"]);
        await AddFlatAsync("area", 64, ["c"]);
        await AddFlatAsync("floor", 60, ["d"], floor: 4);
        await AddFlatAsync("floors", 60, ["e"], floors: 10);

        await RunAsync();

        Assert.Equal(["a", "b"], _photos.Requested);
        Assert.Equal(7, await GetFingerprintAsync("a"));
        Assert.Null(await GetFingerprintAsync("c"));
    }

    [Fact]
    public async Task Job_WhenTheOtherFlatIsArchived_TakesNothing()
    {
        await AddFlatAsync("1", 60, ["a"]);
        await AddFlatAsync("2", 60, ["b"], isDeleted: true);

        await RunAsync();

        Assert.Empty(_photos.Requested);
    }

    [Fact]
    public async Task Job_WhenFlatWaitsForItsGrade_LeavesItsPhotosToGrading()
    {
        await AddFlatAsync("1", 60, ["a"]);
        await AddFlatAsync("2", 60, ["b"], isGraded: false);

        await RunAsync();

        Assert.Equal(["a"], _photos.Requested);
    }

    [Fact]
    public async Task Job_WhenFloorIsUnknown_TakesNothing()
    {
        await AddFlatAsync("1", 60, ["a"], floor: 0);
        await AddFlatAsync("2", 60, ["b"], floor: 0);

        await RunAsync();

        Assert.Empty(_photos.Requested);
    }

    [Fact]
    public async Task Job_TakesTheFirstPhotosOfAFlat()
    {
        await AddFlatAsync("1", 60, Enumerable.Range(1, 10).Select(x => $"p-{x}").ToArray());
        await AddFlatAsync("2", 60, ["b"]);

        await RunAsync();

        Assert.Equal(9, _photos.Requested.Count);
        Assert.DoesNotContain("p-9", _photos.Requested);
    }

    [Fact]
    public async Task Job_WhenPhotoIsGoneOrNotAnImage_DoesNotTakeItAgain()
    {
        await AddFlatAsync("1", 60, ["gone", "text"]);
        await AddFlatAsync("2", 60, ["b"]);

        await RunAsync();
        await RunAsync();

        Assert.Equal(["gone", "text", "b"], _photos.Requested);
        Assert.Equal(PhotoFingerprint.None, await GetFingerprintAsync("gone"));
        Assert.Equal(PhotoFingerprint.None, await GetFingerprintAsync("text"));
    }

    [Fact]
    public async Task Job_WhenPhotosAreNotReceived_PausesAndGoesOnFromTheNextPhoto()
    {
        await AddFlatAsync("1", 60, ["refused-1", "busy", "refused-2", "a"]);
        await AddFlatAsync("2", 60, ["b"]);

        Assert.Equal(TimeSpan.FromMinutes(10), await RunAsync());
        Assert.Equal(["refused-1", "busy", "refused-2"], _photos.Requested);
        Assert.Null(await GetFingerprintAsync("refused-1"));

        _photos.Requested.Clear();
        Assert.Equal(TimeSpan.FromHours(1), await RunAsync());
        Assert.Equal(["a", "b"], _photos.Requested);

        // the next pass tries the refused ones again
        _photos.Requested.Clear();
        await RunAsync();
        Assert.Equal(["refused-1", "busy", "refused-2"], _photos.Requested);
    }
}
