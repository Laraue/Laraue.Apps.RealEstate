namespace Laraue.Apps.RealEstate.Crawling.Contracts;

public record State
{
    public int LastPage { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public HashSet<long> UpdatedAdvertisements { get; set; } = new();

    /// <summary>
    /// How many list pages in a row had nothing new or changed.
    /// </summary>
    public int UnchangedPages { get; set; }

    /// <summary>
    /// The session ended because a list page had no flats.
    /// </summary>
    public bool EndedOnEmptyPage { get; set; }
}
