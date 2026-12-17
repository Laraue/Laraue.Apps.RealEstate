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
        services.Configure<SsGeCrawlerOptions>(configuration.GetRequiredSection(SsGeSection));

        // one client for the whole host, it keeps the pause between requests
        services.AddSingleton<ISsGeClient>(sp => new SsGeClient(
            new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            }),
            sp.GetRequiredService<IOptions<SsGeCrawlerOptions>>()));

        services.AddScoped<IAdvertisementProcessor, AdvertisementProcessor>();
        services.AddCrawlingService<SsGeCrawlerJob, SsGeListPage, int, State>("SsGeCrawler");
    }
}
