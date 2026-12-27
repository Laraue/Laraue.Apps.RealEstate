using Laraue.Core.DataAccess.Contracts;

namespace Laraue.Apps.RealEstate.Contracts;

public interface IAdvertisementService
{
    /// <summary>
    /// Get top advertisements for the passed criteria. A flat with several advertisements is there once, by its main one.
    /// </summary>
    /// <returns></returns>
    Task<IShortPaginatedResult<AdvertisementDto>> GetAdvertisementsAsync(
        AdvertisementsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same as <see cref="GetAdvertisementsAsync"/>, but only flats the bot has not shown to the user and that had no
    /// advertisement at the passed time. A flat that is advertised again is not new.
    /// </summary>
    Task<IShortPaginatedResult<AdvertisementDto>> GetNewAdvertisementsAsync(
        AdvertisementsRequest request,
        Guid userId,
        DateTime foundAfter,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Find a flat by id and tell a removed flat from one that never was there.
    /// </summary>
    Task<AdvertisementLookup> FindAdvertisementAsync(
        long id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Get every flat that is shown, to list their pages in a sitemap. Ordered by id.
    /// </summary>
    Task<IList<AdvertisementSitemapItemDto>> GetSitemapAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get districts and subdistricts that have flats.
    /// </summary>
    Task<IList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get common chart with data for the each day in the passed date range.
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    Task<IList<MainChartDayItemDto>> GetMainChartAsync(
        RangeChartRequest request);
    
    /// <summary>
    /// Get common chart with data for the each day in specified dates.
    /// </summary>
    /// <param name="dates"></param>
    /// <returns></returns>
    Task<IList<MainChartDayItemDto>> GetMainChartAsync(
        IEnumerable<DateTime> dates);
}