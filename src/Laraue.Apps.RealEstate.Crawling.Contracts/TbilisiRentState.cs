namespace Laraue.Apps.RealEstate.Crawling.Contracts;

/// <summary>
/// State of the tbilisi-rent.ge crawler. One session reads the sitemap, then the pages in <see cref="Queue"/>.
/// </summary>
public record TbilisiRentState
{
    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    /// <summary>
    /// The queue of the session is built from the sitemap once, so a session continues after a restart.
    /// </summary>
    public bool QueueBuilt { get; set; }

    /// <summary>
    /// Pages left to read in this session.
    /// </summary>
    public List<long> Queue { get; set; } = [];

    /// <summary>
    /// Identifiers of the flats saved in this session.
    /// </summary>
    public HashSet<long> UpdatedAdvertisements { get; set; } = [];

    /// <summary>
    /// Pages that are not for sale or can't be used. They stay in the sitemap, so they are remembered
    /// to not read them again. Kept between sessions.
    /// </summary>
    public HashSet<long> SkippedIds { get; set; } = [];
}
