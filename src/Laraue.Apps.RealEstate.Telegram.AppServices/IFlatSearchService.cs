using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public interface IFlatSearchService
{
    /// <summary>
    /// The search of the user, null when there was none yet.
    /// </summary>
    Task<FlatSearch?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replace the search of the user. Notifications stay as they were, and tell about the flats found from now on.
    /// </summary>
    Task<FlatSearch> SaveAsync(Guid userId, int? rooms, Budget budget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Turn the notifications on or off. False when the user has no search to be told about.
    /// </summary>
    Task<bool> SetNotificationsAsync(Guid userId, bool isEnabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// The best value flats for the search, without the risky ones. They are remembered as shown to the user.
    /// </summary>
    Task<IReadOnlyList<AdvertisementDto>> ShowBestFlatsAsync(
        FlatSearch search,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The best value flats for the search that appeared after the passed time and were not shown to the user yet. They
    /// are not remembered: that is done once they are sent.
    /// </summary>
    Task<IReadOnlyList<AdvertisementDto>> FindNewFlatsAsync(
        FlatSearch search,
        DateTime foundAfter,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remember the flats as shown to the user.
    /// </summary>
    Task RememberAsSentAsync(
        Guid userId,
        IReadOnlyList<AdvertisementDto> flats,
        CancellationToken cancellationToken = default);
}
