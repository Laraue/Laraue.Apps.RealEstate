using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Crawling.Crawler.EfCore;
using Microsoft.Extensions.Options;

namespace Laraue.Apps.RealEstate.CrawlingHost;

public static class ServiceCollectionExtensions
{
    private const string SsGeSection = "Crawlers:SsGe";
    private const string TbilisiRentSection = "Crawlers:TbilisiRent";

    /// <summary>
    /// Adds every crawler turned on by <c>Enabled</c> in its section. The shared services are added once.
    /// </summary>
    public static void AddCrawlers(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<CrawlerMetrics>();
        services.AddScoped<IAdvertisementProcessor, AdvertisementProcessor>();

        if (configuration.GetValue<bool>($"{SsGeSection}:Enabled"))
        {
            services.AddSsGeCrawler(configuration);
        }

        if (configuration.GetValue<bool>($"{TbilisiRentSection}:Enabled"))
        {
            services.AddTbilisiRentCrawler(configuration);
        }
    }

    private static void AddSsGeCrawler(this IServiceCollection services, IConfiguration configuration)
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
            .Validate(o => o.Evomi?.IsValid() != false,
                $"Set an HTTPS Endpoint, Username, Password and a two-letter Country under {SsGeSection}:Evomi.")
            .ValidateOnStart();

        // A single ss.ge client keeps the delay between both list and detail requests.
        services.AddSingleton<ISsGeClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<SsGeCrawlerOptions>>();
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                Proxy = options.Value.Evomi?.CreateProxy(),
            };

            return new SsGeClient(new HttpClient(handler), options);
        });

        services.AddCrawlingService<SsGeCrawlerJob, SsGeListPage, int, State>("SsGeCrawler");
    }

    private static void AddTbilisiRentCrawler(this IServiceCollection services, IConfiguration configuration)
    {
        // a missing delay would be zero and the site would get requests without pauses
        services.AddOptions<TbilisiRentCrawlerOptions>()
            .Bind(configuration.GetRequiredSection(TbilisiRentSection))
            .Validate(
                o => !string.IsNullOrEmpty(o.SitemapUrl)
                    && !string.IsNullOrEmpty(o.FlatUrl)
                    && !string.IsNullOrEmpty(o.UserAgent)
                    && o.CityId > 0
                    && o.RequestDelay > TimeSpan.Zero
                    && o.TimeBetweenSessions > TimeSpan.Zero
                    && o.PauseWhenBlocked > TimeSpan.Zero
                    && o.PauseWhenUnreachable > TimeSpan.Zero
                    && o.MaxNewPerSession > 0
                    && o.RefreshAfter > TimeSpan.Zero
                    && o.MaxRefreshPerSession > 0,
                $"Every setting of {TbilisiRentSection} is required")
            .ValidateOnStart();

        // one client for the whole host, it keeps the pause between requests
        services.AddSingleton<ITbilisiRentClient>(sp => new TbilisiRentClient(
            new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            }),
            sp.GetRequiredService<IOptions<TbilisiRentCrawlerOptions>>()));

        services.AddCrawlingService<TbilisiRentCrawlerJob, TbilisiRentFlat, long, TbilisiRentState>(
            "TbilisiRentCrawler");
    }
}
