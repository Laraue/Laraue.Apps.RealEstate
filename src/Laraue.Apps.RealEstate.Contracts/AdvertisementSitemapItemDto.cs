namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// What the frontend needs to write the address of a flat's page into its sitemap.
/// </summary>
/// <param name="Id">Flat id.</param>
/// <param name="RoomsCount">Rooms, 0 for a studio.</param>
/// <param name="Square">Area, rounded the same way as in <see cref="AdvertisementDto"/>: the address is built from it.</param>
/// <param name="District">District, if known.</param>
/// <param name="UpdatedAt">When the flat last changed.</param>
public sealed record AdvertisementSitemapItemDto(
    long Id,
    int RoomsCount,
    decimal Square,
    string? District,
    DateTime UpdatedAt);
