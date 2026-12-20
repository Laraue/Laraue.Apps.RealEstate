namespace Laraue.Apps.RealEstate.Crawling.Contracts;

public record State
{
    public int LastPage { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public HashSet<long> UpdatedAdvertisements { get; set; } = new();

    /// <summary>
    /// When the last finished session started. Flats ordered after it were all seen by that session.
    /// </summary>
    public DateTime? PreviousSessionStartedAt { get; set; }

    /// <summary>
    /// The session ends on a page whose flats were all ordered before this. Null reads pages up to the page limit.
    /// </summary>
    public DateTime? CutoffAt { get; set; }

    /// <summary>
    /// The session ended because a list page had no flats.
    /// </summary>
    public bool EndedOnEmptyPage { get; set; }
}
