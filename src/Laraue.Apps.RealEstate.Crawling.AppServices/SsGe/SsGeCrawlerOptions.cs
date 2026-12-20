namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

public sealed class SsGeCrawlerOptions
{
    /// <summary>
    /// List page address, <c>{0}</c> is the page number.
    /// </summary>
    public required string ListUrl { get; init; }

    public required long CityId { get; init; }

    public required string UserAgent { get; init; }

    /// <summary>
    /// The least time between two requests to the site.
    /// </summary>
    public required TimeSpan RequestDelay { get; init; }

    public required TimeSpan TimeBetweenSessions { get; init; }

    /// <summary>
    /// How long to stay away after the site refuses a request.
    /// </summary>
    public required TimeSpan PauseWhenBlocked { get; init; }

    /// <summary>
    /// How long to wait before asking again after a network failure or a timeout.
    /// </summary>
    public required TimeSpan PauseWhenUnreachable { get; init; }

    public required int MaxPagesPerSession { get; init; }

    /// <summary>
    /// The list is sorted by the time a flat was published or moved up, newest first. A session ends on the first
    /// page whose flats were all ordered before the start of the previous session minus this time. It covers the
    /// time a list page needs to change while the session runs, and the flats that were not sorted strictly.
    /// </summary>
    public required TimeSpan SessionOverlap { get; init; }

    /// <summary>
    /// The paid proxy for requests to the site; no proxy when missing or turned off.
    /// </summary>
    public SsGeEvomiOptions? Evomi { get; init; }
}
