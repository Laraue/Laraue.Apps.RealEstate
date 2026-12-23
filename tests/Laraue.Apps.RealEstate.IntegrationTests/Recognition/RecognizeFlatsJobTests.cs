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
public class RecognizeFlatsJobTests : TestWithDatabase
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

    public override void Dispose()
    {
        _collector.Dispose();
        _metrics.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// The first byte of the "photo" is its grade, so every downloaded photo is a kitchen.
    /// </summary>
    private sealed class Recognizer : IPhotoRecognizer
    {
        public int Released { get; private set; }

        public PhotoRecognition Recognize(byte[] file) => new(PhotoType.Kitchen, file[0]) { Fingerprint = file[0] };

        public long? GetFingerprint(byte[] file) => file[0];

        public void Release() => Released++;
    }

    /// <summary>
    /// A description that says "urgent" is an urgent sale, one that says "furniture" has furniture.
    /// </summary>
    private sealed class Tagger : IDescriptionTagger
    {
        public int Version { get; init; } = 1;

        public int Calls { get; private set; }

        public decimal? LastSquare { get; private set; }

        public DescriptionTags Tag(string? description, decimal square)
        {
            Calls++;
            LastSquare = square;

            return (description?.Contains("urgent") == true ? DescriptionTags.UrgentSale : DescriptionTags.None)
                | (description?.Contains("furniture") == true ? DescriptionTags.FurnitureIncluded : DescriptionTags.None);
        }
    }

    private readonly Recognizer _recognizer = new();
    private readonly Tagger _tagger = new();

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

    private Task RunAsync(Tagger? tagger = null)
    {
        var job = new RecognizeFlatsJob(
            DbContext,
            _recognizer,
            tagger ?? _tagger,
            new PhotoClient(
                new HttpClient(new Photos()),
                Options.Create(new RecognitionOptions
                {
                    ModelPath = "",
                    Threads = 1,
                    RequestDelay = TimeSpan.Zero,
                    UserAgent = "tests",
                }),
                NullLogger<PhotoClient>.Instance),
            new DateTimeProvider(),
            _metrics,
            NullLogger<RecognizeFlatsJob>.Instance);

        return job.ExecuteAsync(new JobState<EmptyJobData> { JobName = "test" });
    }

    private async Task AddFlatAsync(string id, params string[] photos)
    {
        await AddFlatAsync(id, condition: null, photos);
    }

    private async Task AddFlatAsync(
        string id,
        string? condition,
        string[] photos,
        string? description = null,
        Action<Advertisement>? configure = null)
    {
        var flat = new Advertisement
        {
            SourceId = id,
            CityId = 1,
            Condition = condition,
            FloorNumber = 3,
            ShortDescription = description,
            UpdatedAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc),
            LinkedImages = photos
                .Select(x => new AdvertisementImage { Image = new Image { Url = "https://photos/" + x } })
                .ToList(),
        };

        configure?.Invoke(flat);
        DbContext.Advertisements.Add(flat);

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
        Assert.Equal(
            [4, 5, null],
            await DbContext.Images.OrderBy(x => x.Url).Select(x => x.Fingerprint).ToArrayAsync());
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

    [Fact]
    public async Task Job_TagsDescriptionTogetherWithTheGrade()
    {
        await AddFlatAsync("1", null, ["4"], "urgent sale with furniture");

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flat = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(DescriptionTags.UrgentSale | DescriptionTags.FurnitureIncluded, flat.TextTags);
        Assert.NotNull(flat.TextAnalyzedAt);
        Assert.Equal(1, flat.TextModelVersion);
        Assert.NotNull(flat.ReadyAt);
        Assert.Equal(1, _collector.Get("recognition.texts"));
        Assert.Equal(1, _collector.Get("recognition.text_tags|tag=urgent_sale"));
        Assert.Equal(1, _collector.Get("recognition.text_tags|tag=furniture_included"));
    }

    [Fact]
    public async Task Job_WhenFlatIsUnfinished_StillTagsDescription()
    {
        await AddFlatAsync("1", "White Frame", ["6"], "urgent");

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        Assert.Equal(DescriptionTags.UrgentSale, (await DbContext.Advertisements.SingleAsync()).TextTags);
    }

    [Fact]
    public async Task Job_WhenPhotoIsNotReceived_DoesNotSaveTags()
    {
        await AddFlatAsync("1", null, ["3", "busy"], "urgent");

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flat = await DbContext.Advertisements.SingleAsync();
        Assert.Null(flat.TextAnalyzedAt);
        Assert.Equal(DescriptionTags.None, flat.TextTags);
        Assert.Equal(0, _collector.Get("recognition.texts"));
    }

    [Fact]
    public async Task Job_WhenDescriptionIsTaggedByTheSameModel_KeepsTheTags()
    {
        // a re-crawl with the same description resets the grade but keeps the tags
        await AddFlatAsync("1", null, ["4"], "urgent", flat =>
        {
            flat.TextTags = DescriptionTags.OwnerDirect;
            flat.TextAnalyzedAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
            flat.TextModelVersion = 1;
        });

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        Assert.Equal(DescriptionTags.OwnerDirect, (await DbContext.Advertisements.SingleAsync()).TextTags);
        Assert.Equal(0, _tagger.Calls);
        Assert.Equal(0, _collector.Get("recognition.texts"));
    }

    [Fact]
    public async Task Job_TagsFlatsThatAreShownAlready_WithoutHidingThem()
    {
        var readyAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
        await AddFlatAsync("1", null, [], "urgent", flat =>
        {
            flat.PredictedAt = readyAt;
            flat.ReadyAt = readyAt;
            flat.RenovationRating = 5;
        });
        await AddFlatAsync("2", null, [], "urgent", flat =>
        {
            flat.PredictedAt = readyAt;
            flat.ReadyAt = readyAt;
            flat.DeletedAt = readyAt;
        });

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var flats = await DbContext.Advertisements.OrderBy(x => x.SourceId).ToListAsync();
        Assert.Equal(DescriptionTags.UrgentSale, flats[0].TextTags);
        Assert.Equal(readyAt, flats[0].ReadyAt);
        Assert.Equal(5, flats[0].RenovationRating);
        // archived flats are not worth the time
        Assert.Null(flats[1].TextAnalyzedAt);
        Assert.Equal(1, _collector.Get("recognition.texts"));
    }

    [Fact]
    public async Task Job_WhenModelFileIsNewer_TagsAgain()
    {
        await AddFlatAsync("1", null, [], "urgent furniture", flat =>
        {
            flat.PredictedAt = flat.ReadyAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
            flat.TextTags = DescriptionTags.UrgentSale;
            flat.TextAnalyzedAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
            flat.TextModelVersion = 1;
        });

        await RunAsync(new Tagger { Version = 2 });
        DbContext.ChangeTracker.Clear();

        var flat = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(DescriptionTags.UrgentSale | DescriptionTags.FurnitureIncluded, flat.TextTags);
        Assert.Equal(2, flat.TextModelVersion);
    }

    [Fact]
    public async Task Job_NewFlat_IsTaggedWithItsListedArea()
    {
        await AddFlatAsync("1", null, ["4"], "urgent", flat => flat.Square = 61.5m);

        await RunAsync();

        Assert.Equal(61.5m, _tagger.LastSquare);
    }

    [Fact]
    public async Task Job_GradedFlatWithoutTags_IsTaggedWithItsListedArea()
    {
        await AddFlatAsync("1", null, [], "urgent", flat =>
        {
            flat.Square = 61.5m;
            flat.PredictedAt = flat.ReadyAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
        });

        await RunAsync();

        Assert.Equal(61.5m, _tagger.LastSquare);
    }

    [Fact]
    public async Task Job_NewDeveloperListing_IsFlaggedNextToTheTagsOfItsText()
    {
        await AddFlatAsync("1", null, ["6"], "urgent", flat => flat.FloorNumber = 0);

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        Assert.Equal(
            DescriptionTags.UrgentSale | DescriptionTags.DeveloperListing,
            (await DbContext.Advertisements.SingleAsync()).TextTags);
        Assert.Equal(1, _collector.Get("recognition.text_tags|tag=developer_listing"));
    }

    [Fact]
    public async Task Job_GradedDeveloperListingWithoutTags_IsFlagged()
    {
        var readyAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);
        await AddFlatAsync("1", null, [], null, flat =>
        {
            flat.FloorNumber = 0;
            flat.PredictedAt = flat.ReadyAt = readyAt;
        });
        await AddFlatAsync("2", "Newly renovated", [], null, flat =>
        {
            flat.FloorNumber = 0;
            flat.PredictedAt = flat.ReadyAt = readyAt;
        });
        await AddFlatAsync("3", null, [], null, flat =>
        {
            flat.SourceType = AdvertisementSource.TbilisiRent;
            flat.FloorNumber = 0;
            flat.PredictedAt = flat.ReadyAt = readyAt;
        });

        await RunAsync();
        DbContext.ChangeTracker.Clear();

        var tags = await DbContext.Advertisements.OrderBy(x => x.SourceId).Select(x => x.TextTags).ToArrayAsync();
        Assert.Equal([DescriptionTags.DeveloperListing, DescriptionTags.None, DescriptionTags.None], tags);
    }

    [Fact]
    public async Task Job_WhenNothingIsLeft_ReleasesThePhotoModel()
    {
        await AddFlatAsync("1", null, ["4"]);

        await RunAsync();

        Assert.Equal(1, _recognizer.Released);
    }

    [Fact]
    public async Task Gauges_ShouldShowFlatsWithoutTags()
    {
        await AddFlatAsync("1", null, ["4"], "urgent");
        await AddFlatAsync("2", null, ["busy"], "urgent");

        await RunAsync();

        // flat 1 is tagged, flat 2 waits for its photos
        Assert.Equal(1, _collector.Get("flats|state=text_waiting"));
    }
}
