using Laraue.Apps.RealEstate.Crawling.Contracts;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;

/// <summary>
/// A page of tbilisi-rent.ge. The site sells and rents flats, only sales are kept.
/// </summary>
public sealed record TbilisiRentPage
{
    public required bool IsSale { get; init; }

    /// <summary>
    /// Null when the page is not a sale, or the flat can't be used: it is not active, or has no price or area.
    /// </summary>
    public Advertisement? Advertisement { get; init; }
}
