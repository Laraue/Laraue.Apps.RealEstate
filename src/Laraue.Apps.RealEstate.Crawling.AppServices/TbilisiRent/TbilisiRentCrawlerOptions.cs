namespace Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;

public sealed class TbilisiRentCrawlerOptions
{
    public required string SitemapUrl { get; init; }

    /// <summary>
    /// Flat page address, <c>{0}</c> is the flat identifier.
    /// </summary>
    public required string FlatUrl { get; init; }

    public required long CityId { get; init; }

    public required string UserAgent { get; init; }

    /// <summary>
    /// The least time between two requests to the site. The site answers 429 to faster crawlers.
    /// </summary>
    public required TimeSpan RequestDelay { get; init; }

    public required TimeSpan TimeBetweenSessions { get; init; }

    /// <summary>
    /// How long to stay away after the site refuses a request and doesn't say for how long.
    /// </summary>
    public required TimeSpan PauseWhenBlocked { get; init; }

    /// <summary>
    /// How long to wait before asking again after a network failure or a timeout.
    /// </summary>
    public required TimeSpan PauseWhenUnreachable { get; init; }

    /// <summary>
    /// How many flats that are not saved yet one session reads, the newest first.
    /// </summary>
    public required int MaxNewPerSession { get; init; }

    /// <summary>
    /// A saved flat is read again when it was last read longer ago than this.
    /// </summary>
    public required TimeSpan RefreshAfter { get; init; }

    /// <summary>
    /// How many saved flats one session reads again, to spread the refresh over the day.
    /// </summary>
    public required int MaxRefreshPerSession { get; init; }
}
