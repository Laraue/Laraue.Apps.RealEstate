namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// The answer to a search of one flat by its id.
/// </summary>
public sealed record AdvertisementLookup(
    AdvertisementLookupStatus Status,
    AdvertisementDto? Advertisement);

public enum AdvertisementLookupStatus
{
    /// <summary>
    /// There is no such flat, or it is not shown yet.
    /// </summary>
    NotFound,

    /// <summary>
    /// The flat is shown.
    /// </summary>
    Found,

    /// <summary>
    /// The flat was shown and is removed: it is not for sale any more.
    /// </summary>
    Gone,
}
