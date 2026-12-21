namespace Laraue.Apps.RealEstate.Contracts;

public interface IAdvertisementStatsService
{
    /// <summary>
    /// Count what the site has analyzed. The counts are kept for a few minutes, so a visit costs no query.
    /// </summary>
    Task<AdvertisementStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
