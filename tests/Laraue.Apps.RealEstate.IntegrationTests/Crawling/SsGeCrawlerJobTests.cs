using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Core.DateTime.Services.Impl;
using Laraue.Core.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Crawling;

[IntegrationTest]
public class SsGeCrawlerJobTests : TestWithDatabase, IDisposable
{
    private sealed class Client(
        Func<int, string> listPage,
        Func<string, string?> flatPage,
        Action<int>? onListRequest = null) : ISsGeClient
    {
        private int _listRequests;

        public Task<string> GetListPageAsync(int page, CancellationToken cancellationToken = default)
        {
            onListRequest?.Invoke(++_listRequests);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(listPage(page));
        }

        public Task<string?> GetFlatPageAsync(string link, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(flatPage(link));
        }
    }

    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "html", name));

    private static string ListPageWithoutFlats()
    {
        var html = Read("ssge-list.html");
        var data = Regex.Match(html, "(<script id=\"__NEXT_DATA__\"[^>]*>)(.*?)(</script>)", RegexOptions.Singleline);
        var json = JsonNode.Parse(data.Groups[2].Value)!;
        json["props"]!["pageProps"]!["applicationList"]!["realStateItemModel"] = new JsonArray();

        return html.Replace(data.Value, data.Groups[1].Value + json.ToJsonString() + data.Groups[3].Value);
    }

    private static readonly SsGeCrawlerOptions Options = new()
    {
        ListUrl = "https://localhost/{0}",
        CityId = 1,
        UserAgent = "tests",
        RequestDelay = TimeSpan.FromMilliseconds(1),
        TimeBetweenSessions = TimeSpan.FromHours(4),
        PauseWhenBlocked = TimeSpan.FromMilliseconds(1),
        PauseWhenUnreachable = TimeSpan.FromMilliseconds(1),
        MaxPagesPerSession = 1,
        StopAfterUnchangedPages = 1,
    };

    private readonly MetricsCollector _collector = new(CrawlerMetrics.MeterName);
    private readonly CrawlerMetrics _metrics;

    public SsGeCrawlerJobTests()
    {
        var services = ServiceCollection.AddMetrics().BuildServiceProvider();
        _metrics = new CrawlerMetrics(
            services.GetRequiredService<IMeterFactory>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new DateTimeProvider());
    }

    private async Task<JobState<State>> RunSessionAsync(Client client, CancellationToken cancellationToken = default)
    {
        var job = new SsGeCrawlerJob(
            NullLogger<SsGeCrawlerJob>.Instance,
            Microsoft.Extensions.Options.Options.Create(Options),
            new DateTimeProvider(),
            DbContext,
            new AdvertisementProcessor(DbContext, new DateTimeProvider()),
            client,
            _metrics);

        var state = new JobState<State> { JobName = "test", JobData = new State() };
        await job.ExecuteAsync(state, cancellationToken);

        return state;
    }

    private static Client Working() => new(_ => Read("ssge-list.html"), _ => Read("ssge-flat.html"));

    [Fact]
    public async Task Session_ShouldCountSavedFlats_WhenListHasNewFlats()
    {
        await RunSessionAsync(Working());

        Assert.Equal(1, _collector.Get("crawler.sessions|result=saved"));
        Assert.Equal(1, _collector.Get("crawler.pages"));
        Assert.True(_collector.Get("crawler.flats_saved") > 0);
        Assert.Equal(_collector.Get("crawler.flats_saved"), _collector.Get("crawler.last_session_flats"));
        Assert.True(_collector.Get("crawler.last_session_finished.timestamp") > 0);
        Assert.Equal(0, _collector.Get("crawler.consecutive_page_failures"));
    }

    [Fact]
    public async Task Session_ShouldBeNothingNew_WhenEveryFlatIsKnown()
    {
        await RunSessionAsync(Working());
        await RunSessionAsync(Working());

        Assert.Equal(1, _collector.Get("crawler.sessions|result=saved"));
        Assert.Equal(1, _collector.Get("crawler.sessions|result=nothing_new"));
        Assert.Equal(0, _collector.Get("crawler.last_session_flats"));
    }

    [Fact]
    public async Task Session_ShouldBeEmptyPage_WhenListHasNoFlats()
    {
        await RunSessionAsync(new Client(_ => ListPageWithoutFlats(), _ => null));

        Assert.Equal(1, _collector.Get("crawler.sessions|result=empty_page"));
        Assert.Equal(0, _collector.Get("crawler.sessions|result=saved"));
    }

    [Fact]
    public async Task Session_ShouldCountSkippedFlats_WhenFlatPagesAreMissing()
    {
        await RunSessionAsync(new Client(_ => Read("ssge-list.html"), _ => null));

        Assert.True(_collector.Get("crawler.flats_skipped") > 0);
    }

    [Theory]
    [InlineData("changed", "parse_failed")]
    [InlineData("blocked", "blocked")]
    [InlineData("offline", "unreachable")]
    [InlineData("too_large", "too_large")]
    public async Task Page_ShouldCountFailuresAndNotFinishSession_WhenListCannotBeRead(string problem, string reason)
    {
        using var cts = new CancellationTokenSource();
        var client = new Client(
            _ => problem switch
            {
                "blocked" => throw new SiteRefusedException(HttpStatusCode.Forbidden),
                "offline" => throw new HttpRequestException("no network"),
                "too_large" => throw new ResponseTooLargeException(200 * 1024),
                _ => "<html><body>a new design</body></html>",
            },
            _ => null,
            // the crawler tries the same page again and again, stop it before the fourth try
            attempt => { if (attempt == 4) cts.Cancel(); });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunSessionAsync(client, cts.Token));

        Assert.Equal(3, _collector.Get($"crawler.page_failures|reason={reason}"));
        Assert.Equal(3, _collector.Get("crawler.consecutive_page_failures"));
        Assert.Equal(0, _collector.Get("crawler.sessions|result=saved"));
    }

    public void Dispose()
    {
        _collector.Dispose();
        _metrics.Dispose();
    }
}
