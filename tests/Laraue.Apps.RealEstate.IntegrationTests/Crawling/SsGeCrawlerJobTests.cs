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
public class SsGeCrawlerJobTests : TestWithDatabase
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

    private const string RateLimitedPage =
        """<script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{"rateLimited":true}}}</script>""";

    private static readonly DateTime PreviousStart = new(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// The list page of the fixture where every flat was ordered at the given time.
    /// </summary>
    private static string ListPageOrderedAt(DateTime orderedAt)
    {
        var html = Read("ssge-list.html");
        var data = Regex.Match(html, "(<script id=\"__NEXT_DATA__\"[^>]*>)(.*?)(</script>)", RegexOptions.Singleline);
        var json = JsonNode.Parse(data.Groups[2].Value)!;
        foreach (var item in json["props"]!["pageProps"]!["applicationList"]!["realStateItemModel"]!.AsArray())
        {
            item!["orderDate"] = orderedAt.ToString("O");
        }

        return html.Replace(data.Value, data.Groups[1].Value + json.ToJsonString() + data.Groups[3].Value);
    }

    private static SsGeCrawlerOptions OptionsWith(int maxPages) => new()
    {
        ListUrl = "https://localhost/{0}",
        CityId = 1,
        UserAgent = "tests",
        RequestDelay = TimeSpan.FromMilliseconds(1),
        TimeBetweenSessions = TimeSpan.FromHours(4),
        PauseWhenBlocked = TimeSpan.FromMilliseconds(1),
        PauseWhenUnreachable = TimeSpan.FromMilliseconds(1),
        MaxPagesPerSession = maxPages,
        SessionOverlap = TimeSpan.FromMinutes(30),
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

    private async Task<JobState<State>> RunSessionAsync(
        Client client,
        CancellationToken cancellationToken = default,
        State? data = null,
        int maxPages = 1)
    {
        var job = new SsGeCrawlerJob(
            NullLogger<SsGeCrawlerJob>.Instance,
            Microsoft.Extensions.Options.Options.Create(OptionsWith(maxPages)),
            new DateTimeProvider(),
            DbContext,
            new AdvertisementProcessor(DbContext, new DateTimeProvider()),
            client,
            _metrics);

        var state = new JobState<State> { JobName = "test", JobData = data ?? new State() };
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
    [InlineData("rate_limited", "blocked")]
    [InlineData("offline", "unreachable")]
    [InlineData("too_large", "too_large")]
    public async Task Page_ShouldCountFailuresAndNotFinishSession_WhenListCannotBeRead(string problem, string reason)
    {
        using var cts = new CancellationTokenSource();
        var client = new Client(
            _ => problem switch
            {
                "blocked" => throw new SiteRefusedException(HttpStatusCode.Forbidden),
                "rate_limited" => RateLimitedPage,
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

    [Fact]
    public async Task Page_ShouldKeepReadFlatsAndRetryOnlyTheRest_WhenFlatPageIsRateLimited()
    {
        var requested = new List<string>();
        var client = new Client(
            _ => Read("ssge-list.html"),
            link =>
            {
                requested.Add(link);
                // the second flat is refused once
                return requested.Count == 2 ? RateLimitedPage : Read("ssge-flat.html");
            });

        var state = await RunSessionAsync(client);

        Assert.Equal(3, requested.Count);
        Assert.NotEqual(requested[0], requested[1]);
        Assert.Equal(requested[1], requested[2]);
        Assert.Equal(2, state.JobData.UpdatedAdvertisements.Count);
        Assert.Equal(2, _collector.Get("crawler.flats_saved"));
        Assert.Equal(0, _collector.Get("crawler.flats_skipped"));
        Assert.Equal(1, _collector.Get("crawler.page_failures|reason=blocked"));
    }

    [Fact]
    public async Task Session_ShouldStopOnFirstPageOlderThanPreviousSession_WhenPreviousSessionIsKnown()
    {
        var requests = 0;
        var client = new Client(
            _ => ListPageOrderedAt(PreviousStart.AddHours(-1)), _ => Read("ssge-flat.html"), _ => requests++);

        await RunSessionAsync(client, data: new State { PreviousSessionStartedAt = PreviousStart }, maxPages: 5);

        Assert.Equal(1, requests);
        Assert.True(_collector.Get("crawler.flats_saved") > 0);
    }

    [Fact]
    public async Task Session_ShouldContinue_WhenPageIsInsideTheOverlapOfPreviousSession()
    {
        var requests = 0;
        // 10 minutes before the previous start is inside the overlap of 30 minutes
        var client = new Client(
            _ => ListPageOrderedAt(PreviousStart.AddMinutes(-10)), _ => Read("ssge-flat.html"), _ => requests++);

        await RunSessionAsync(client, data: new State { PreviousSessionStartedAt = PreviousStart }, maxPages: 3);

        Assert.Equal(3, requests);
    }

    [Fact]
    public async Task Session_ShouldReadUpToPageLimit_WhenThereIsNoPreviousSession()
    {
        var requests = 0;
        var client = new Client(
            _ => ListPageOrderedAt(PreviousStart.AddDays(-30)), _ => Read("ssge-flat.html"), _ => requests++);

        var state = await RunSessionAsync(client, maxPages: 3);

        Assert.Equal(3, requests);
        Assert.Null(state.JobData.CutoffAt);
    }

    [Fact]
    public async Task Session_ShouldReadUpToPageLimit_WhenListHasNoDates()
    {
        var requests = 0;
        var client = new Client(_ => Read("ssge-list.html"), _ => Read("ssge-flat.html"), _ => requests++);

        await RunSessionAsync(client, data: new State { PreviousSessionStartedAt = PreviousStart }, maxPages: 3);

        Assert.Equal(3, requests);
    }

    [Fact]
    public async Task Session_ShouldRememberItsStart_WhenItFinishes()
    {
        var state = await RunSessionAsync(Working());

        Assert.NotNull(state.JobData.StartedAt);
        Assert.Equal(state.JobData.StartedAt, state.JobData.PreviousSessionStartedAt);
    }

    [Fact]
    public async Task Session_ShouldKeepPreviousStart_WhenListHasNoFlats()
    {
        var state = await RunSessionAsync(
            new Client(_ => ListPageWithoutFlats(), _ => null),
            data: new State { PreviousSessionStartedAt = PreviousStart });

        Assert.Equal(PreviousStart, state.JobData.PreviousSessionStartedAt);
    }

    [Fact]
    public async Task Session_ShouldSetCutoffBeforePreviousStartByTheOverlap()
    {
        var state = await RunSessionAsync(
            Working(), data: new State { PreviousSessionStartedAt = PreviousStart });

        Assert.Equal(PreviousStart - TimeSpan.FromMinutes(30), state.JobData.CutoffAt);
    }

    public override void Dispose()
    {
        _collector.Dispose();
        _metrics.Dispose();
        base.Dispose();
    }
}
