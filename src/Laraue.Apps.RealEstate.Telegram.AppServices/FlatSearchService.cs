using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DataAccess.Contracts;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public sealed class FlatSearchService(
    AdvertisementsDbContext dbContext,
    IAdvertisementService advertisementService,
    IDateTimeProvider dateTimeProvider)
    : IFlatSearchService
{
    private const int FlatsInMessage = 5;

    public Task<FlatSearch?> FindAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.FlatSearches
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);
    }

    public async Task<FlatSearch> SaveAsync(
        Guid userId,
        int? rooms,
        Budget budget,
        CancellationToken cancellationToken = default)
    {
        var search = await dbContext.FlatSearches
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (search is null)
        {
            search = new FlatSearch { UserId = userId };
            dbContext.FlatSearches.Add(search);
        }

        search.RoomsCount = rooms;
        search.MinPrice = budget.MinPrice;
        search.MaxPrice = budget.MaxPrice;

        // without this the older flats of the new search would all come as new
        if (search.NotificationsSince is not null)
        {
            search.NotificationsSince = dateTimeProvider.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return search;
    }

    public async Task<bool> SetNotificationsAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken = default)
    {
        var search = await dbContext.FlatSearches
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (search is null)
        {
            return false;
        }

        // a second tap on "turn on" must not move the time, the flats found between the taps would be lost
        search.NotificationsSince = isEnabled
            ? search.NotificationsSince ?? dateTimeProvider.UtcNow
            : null;

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<AdvertisementDto>> ShowBestFlatsAsync(
        FlatSearch search,
        CancellationToken cancellationToken = default)
    {
        var flats = await advertisementService.GetAdvertisementsAsync(ToRequest(search), cancellationToken);

        var result = flats.Data.ToArray();
        await RememberAsSentAsync(search.UserId, result, cancellationToken);

        return result;
    }

    public async Task<IReadOnlyList<AdvertisementDto>> FindNewFlatsAsync(
        FlatSearch search,
        DateTime foundAfter,
        CancellationToken cancellationToken = default)
    {
        var flats = await advertisementService.GetNewAdvertisementsAsync(
            ToRequest(search),
            search.UserId,
            foundAfter,
            cancellationToken);

        return flats.Data.ToArray();
    }

    public async Task RememberAsSentAsync(
        Guid userId,
        IReadOnlyList<AdvertisementDto> flats,
        CancellationToken cancellationToken = default)
    {
        var advertisementIds = flats.Select(x => x.Id).ToArray();
        var alreadySent = await dbContext.SentFlats
            .Where(x => x.UserId == userId && advertisementIds.Contains(x.AdvertisementId))
            .Select(x => x.AdvertisementId)
            .ToArrayAsync(cancellationToken);

        dbContext.SentFlats.AddRange(advertisementIds
            .Except(alreadySent)
            .Select(x => new SentFlat
            {
                UserId = userId,
                AdvertisementId = x,
                SentAt = dateTimeProvider.UtcNow,
            }));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static AdvertisementsRequest ToRequest(FlatSearch search)
    {
        return new AdvertisementsRequest
        {
            Filter = new Filter
            {
                RoomsCount = RoomsOption.ToFilter(search.RoomsCount),
                MinPrice = search.MinPrice,
                MaxPrice = search.MaxPrice,
                Trusted = true,
                SortBy = AdvertisementsSort.BestValue,
                SortOrderBy = SortOrder.Descending,
            },
            Pagination = new PaginationData { PerPage = FlatsInMessage },
        };
    }
}
