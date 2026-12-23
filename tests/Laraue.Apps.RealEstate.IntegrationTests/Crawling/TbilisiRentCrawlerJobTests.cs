using System.Diagnostics.Metrics;
using System.Net;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Crawling;

[IntegrationTest]
public class TbilisiRentCrawlerJobTests : TestWithDatabase
{
    private const long Sale = 900001;
    private const long Rental = 900002;
    private const long Frame = 900003;

    private sealed class Client : ITbilisiRentClient
    {
        public List<long> Listed { get; set; } = [Sale, Rental, Frame];

        public List<long> Requested { get; } = [];

        public int SitemapRequests { get; private set; }

        public Action<int>? OnSitemapRequest { get; init; }

        public Func<string>? Sitemap { get; init; }

        public Task<string> GetSitemapAsync(CancellationToken cancellationToken = default)
        {
            OnSitemapRequest?.Invoke(++SitemapRequests);
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(Sitemap?.Invoke() ?? SitemapOf(Listed));
        }

        public Task<string?> GetFlatPageAsync(long id, CancellationToken cancellationToken = default)
        {
            Requested.Add(id);

            // the number in the fixture is the flat identifier
            return Task.FromResult<string?>(Read(id == Rental ? "tbilisirent-rental.html"
                    : id == Frame ? "tbilisirent-frame.html"
                    : "tbilisirent-sale.html")
                .Replace("900001", id.ToString()).Replace("900002", id.ToString()).Replace("900003", id.ToString()));
        }
    }

    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "html", name));

    private static string SitemapOf(IEnumerable<long> ids) =>
        "<urlset><url><loc>https://tbilisi-rent.ge/list</loc></url>"
        + string.Concat(ids.Select(id => $"<url><loc>https://tbilisi-rent.ge/details?id={id}</loc></url>"))
        + "</urlset>";

    private static TbilisiRentCrawlerOptions Options(TimeSpan? refreshAfter = null, int maxNew = 100) => new()
    {
        SitemapUrl = "https://localhost/sitemap.xml",
        FlatUrl = "https://localhost/details?id={0}",
        CityId = 1,
        UserAgent = "tests",
        RequestDelay = TimeSpan.FromMilliseconds(1),
        TimeBetweenSessions = TimeSpan.FromMinutes(30),
        PauseWhenBlocked = TimeSpan.FromMilliseconds(1),
        PauseWhenUnreachable = TimeSpan.FromMilliseconds(1),
        MaxNewPerSession = maxNew,
        RefreshAfter = refreshAfter ?? TimeSpan.FromHours(24),
        MaxRefreshPerSession = 10,
    };

    private readonly MetricsCollector _collector = new(CrawlerMetrics.MeterName);
    private readonly CrawlerMetrics _metrics;
    private readonly JobState<TbilisiRentState> _state = new() { JobName = "test", JobData = new TbilisiRentState() };

    public TbilisiRentCrawlerJobTests()
    {
        var services = ServiceCollection.AddMetrics().BuildServiceProvider();
        _metrics = new CrawlerMetrics(
            services.GetRequiredService<IMeterFactory>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());
    }

    private async Task RunSessionAsync(
        Client client,
        TbilisiRentCrawlerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var job = new TbilisiRentCrawlerJob(
            NullLogger<TbilisiRentCrawlerJob>.Instance,
            Microsoft.Extensions.Options.Options.Create(options ?? Options()),
            new DateTimeProvider(),
            DbContext,
            new AdvertisementProcessor(DbContext, new DateTimeProvider()),
            client,
            _metrics);

        await job.ExecuteAsync(_state, cancellationToken);
    }

    private Task<Dictionary<string, DateTime?>> GetDeletedAtAsync() => DbContext.Advertisements
        .AsNoTracking()
        .Where(x => x.SourceType == AdvertisementSource.TbilisiRent)
        .ToDictionaryAsync(x => x.SourceId, x => x.DeletedAt);

    [Fact]
    public async Task Session_ShouldSaveOnlySales_WhenSitemapHasSalesAndRentals()
    {
        await RunSessionAsync(new Client());

        var flats = await GetDeletedAtAsync();
        Assert.Equal([Sale.ToString(), Frame.ToString()], flats.Keys.Order());
        Assert.All(flats.Values, deletedAt => Assert.Null(deletedAt));
        Assert.Equal(1, _collector.Get("crawler.sessions|result=saved"));
        Assert.Equal(3, _collector.Get("crawler.pages"));
        Assert.Equal(2, _collector.Get("crawler.flats_saved"));
        Assert.Equal(2, _collector.Get("crawler.last_session_flats"));
        Assert.Contains(Rental, _state.JobData.SkippedIds);
    }

    [Fact]
    public async Task Session_ShouldBeNothingNew_WhenEveryFlatIsKnown()
    {
        var client = new Client();
        await RunSessionAsync(client);
        client.Requested.Clear();

        await RunSessionAsync(client);

        Assert.Empty(client.Requested);
        Assert.Equal(1, _collector.Get("crawler.sessions|result=nothing_new"));
        Assert.Equal(0, _collector.Get("crawler.last_session_flats"));
    }

    [Fact]
    public async Task Session_ShouldReadNewestFlatsFirst_WhenLimitIsReached()
    {
        var client = new Client { Listed = [100, 300, 200] };

        await RunSessionAsync(client, Options(maxNew: 2));

        Assert.Equal([300L, 200L], client.Requested);
    }

    [Fact]
    public async Task Session_ShouldArchiveFlat_WhenItLeftTheSitemap()
    {
        var client = new Client();
        await RunSessionAsync(client);

        client.Listed = [Sale, Rental];
        await RunSessionAsync(client);

        var flats = await GetDeletedAtAsync();
        Assert.Null(flats[Sale.ToString()]);
        Assert.NotNull(flats[Frame.ToString()]);
    }

    [Fact]
    public async Task Session_ShouldRefreshSavedFlatWithoutGradingAgain_WhenFlatIsUnchanged()
    {
        var client = new Client();
        await RunSessionAsync(client);
        await DbContext.Advertisements.ExecuteUpdateAsync(x => x
            .SetProperty(a => a.PredictedAt, DateTime.UtcNow)
            .SetProperty(a => a.CrawledAt, DateTime.UtcNow.AddDays(-2)));
        client.Requested.Clear();

        await RunSessionAsync(client, Options(refreshAfter: TimeSpan.FromHours(24)));

        Assert.Equal([Sale, Frame], client.Requested.Order());
        var flats = await DbContext.Advertisements.AsNoTracking().ToListAsync();
        Assert.All(flats, flat => Assert.NotNull(flat.PredictedAt));
        Assert.All(flats, flat => Assert.True(flat.CrawledAt > DateTime.UtcNow.AddMinutes(-5)));
        Assert.Equal(0, _collector.Get("crawler.last_session_flats"));
    }

    [Fact]
    public async Task Session_ShouldSaveAgain_WhenPriceChanged()
    {
        var client = new Client();
        await RunSessionAsync(client);
        await DbContext.Advertisements.ExecuteUpdateAsync(x => x
            .SetProperty(a => a.ListedPrice, 1m)
            .SetProperty(a => a.PredictedAt, DateTime.UtcNow)
            .SetProperty(a => a.CrawledAt, DateTime.UtcNow.AddDays(-2)));

        await RunSessionAsync(client);

        Assert.Equal(2, _collector.Get("crawler.last_session_flats"));
        var flat = await DbContext.Advertisements.AsNoTracking().FirstAsync();
        Assert.Equal(125000m, flat.ListedPrice);
        Assert.Null(flat.PredictedAt);
    }

    [Theory]
    [InlineData("changed", "parse_failed")]
    [InlineData("shrunk", "parse_failed")]
    [InlineData("blocked", "blocked")]
    [InlineData("offline", "unreachable")]
    public async Task Session_ShouldCountFailuresAndNotFinish_WhenSitemapCannotBeUsed(string problem, string reason)
    {
        using var cts = new CancellationTokenSource();
        if (problem == "shrunk")
        {
            // twelve saved flats, ten of them are gone from the sitemap
            var ids = Enumerable.Range(1, 12).Select(x => (long)x).ToArray();
            await RunSessionAsync(new Client { Listed = ids.ToList() });
            Assert.Equal(12, await DbContext.Advertisements.CountAsync(x => x.DeletedAt == null));
        }

        var client = new Client
        {
            Sitemap = () => problem switch
            {
                "blocked" => throw new SiteRefusedException(HttpStatusCode.TooManyRequests),
                "offline" => throw new HttpRequestException("no network"),
                "shrunk" => SitemapOf([1, 2]),
                _ => "<html>a new design</html>",
            },
            // the crawler tries again and again, stop it before the fourth try
            OnSitemapRequest = attempt => { if (attempt == 4) cts.Cancel(); },
        };
        _state.JobData.FinishedAt = null;
        _state.JobData.StartedAt = null;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RunSessionAsync(client, cancellationToken: cts.Token));

        Assert.Equal(3, _collector.Get($"crawler.page_failures|reason={reason}"));
        Assert.Equal(3, _collector.Get("crawler.consecutive_page_failures"));
        Assert.Equal(0, await DbContext.Advertisements.CountAsync(x => x.DeletedAt != null));
    }

    public override void Dispose()
    {
        _collector.Dispose();
        _metrics.Dispose();
        base.Dispose();
    }
}
