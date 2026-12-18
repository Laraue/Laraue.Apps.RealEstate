using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Crawling.Crawler.EfCore;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.CrawlingHost;

public static class ServiceCollectionExtensions
{
    private const string SsGeSection = "Crawlers:SsGe";

    public static void AddSsGeCrawler(this IServiceCollection services, IConfiguration configuration)
    {
        // a missing delay would be zero and the site would get requests without pauses
        services.AddOptions<SsGeCrawlerOptions>()
            .Bind(configuration.GetRequiredSection(SsGeSection))
            .Validate(
                o => !string.IsNullOrEmpty(o.ListUrl)
                    && !string.IsNullOrEmpty(o.UserAgent)
                    && o.CityId > 0
                    && o.RequestDelay > TimeSpan.Zero
                    && o.TimeBetweenSessions > TimeSpan.Zero
                    && o.PauseWhenBlocked > TimeSpan.Zero
                    && o.PauseWhenUnreachable > TimeSpan.Zero
                    && o.MaxPagesPerSession > 0
                    && o.StopAfterUnchangedPages > 0,
                $"Every setting of {SsGeSection} is required")
            .ValidateOnStart();

        // one client for the whole host, it keeps the pause between requests
        services.AddSingleton<ISsGeClient>(sp => new SsGeClient(
            new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            }),
            sp.GetRequiredService<IOptions<SsGeCrawlerOptions>>()));

        services.AddSingleton<CrawlerMetrics>();
        services.AddScoped<IAdvertisementProcessor, AdvertisementProcessor>();
        services.AddCrawlingService<SsGeCrawlerJob, SsGeListPage, int, State>("SsGeCrawler");
    }
}
