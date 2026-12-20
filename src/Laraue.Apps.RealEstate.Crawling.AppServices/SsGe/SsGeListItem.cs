using Laraue.Apps.RealEstate.Contracts;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

/// <summary>
/// A flat as the list page shows it: enough to tell whether its page has to be read.
/// </summary>
public sealed record SsGeListItem
{
    public required string Id { get; init; }

    /// <summary>
    /// Address of the flat page, relative to the site.
    /// </summary>
    public required string Link { get; init; }

    /// <summary>
    /// Null when the price is negotiable.
    /// </summary>
    public decimal? ListedPrice { get; init; }

    public Currency Currency { get; init; }

    public decimal Square { get; init; }

    public int FloorNumber { get; init; }

    public DateTime? PublishedAt { get; init; }

    /// <summary>
    /// When the flat was published or last moved up. The list is sorted by it, newest first.
    /// </summary>
    public DateTime? OrderedAt { get; init; }
}
