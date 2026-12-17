namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

public sealed class SsGeCrawlerOptions
{
    /// <summary>
    /// List page address, <c>{0}</c> is the page number.
    /// </summary>
    public required string ListUrl { get; init; }

    public long CityId { get; init; } = 1;

    public required string UserAgent { get; init; }

    /// <summary>
    /// The least time between two requests to the site.
    /// </summary>
    public TimeSpan RequestDelay { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan TimeBetweenSessions { get; init; } = TimeSpan.FromHours(4);

    /// <summary>
    /// How long to stay away after the site refuses a request.
    /// </summary>
    public TimeSpan PauseWhenBlocked { get; init; } = TimeSpan.FromMinutes(30);

    public int MaxPagesPerSession { get; init; } = 50;

    /// <summary>
    /// The session ends after this many pages in a row with nothing new or changed.
    /// Paid ads come first on the site, so one such page means little.
    /// </summary>
    public int StopAfterUnchangedPages { get; init; } = 5;
}
