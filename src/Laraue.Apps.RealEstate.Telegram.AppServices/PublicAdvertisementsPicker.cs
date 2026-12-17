using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DataAccess.Contracts;
using Laraue.Core.DateTime.Services.Abstractions;
using LinqToDB.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public sealed class PublicAdvertisementsPicker : IPublicAdvertisementsPicker
{
    private readonly AdvertisementsDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IAdvertisementService _advertisementService;

    public PublicAdvertisementsPicker(
        AdvertisementsDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        IAdvertisementService advertisementService)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
        _advertisementService = advertisementService;
    }

    public async Task<BestAdvertisementsGroupResponse> GetBestSinceSessionAsync(
        long? previousSessionId,
        CancellationToken cancellationToken = default)
    {
        var minValue = DateTime.MinValue;
        if (previousSessionId is not null)
        {
            var previousSession = await _dbContext.CrawlingSessions
                .Where(x => x.Id == previousSessionId)
                .FirstAsyncEF(cancellationToken);

            minValue = previousSession.FinishedAt;
        }
        
        var lastSession = await _dbContext.CrawlingSessions
            .OrderByDescending(x => x.FinishedAt)
            .FirstOrDefaultAsyncEF(cancellationToken);

        var maxDate = lastSession?.FinishedAt ?? _dateTimeProvider.UtcNow;
        
        var request = new AdvertisementsRequest
        {
            Filter = new Filter
            {
                MaxDate = maxDate,
                MinDate = minValue,
                MinRenovationRating = 5,
                SortBy = AdvertisementsSort.UpdatedAt,
                SortOrderBy = SortOrder.Descending,
                MinPrice = 5_000_000,
                MaxPrice = 8_999_999,
            },
            Pagination = new PaginationData
            {
                PerPage = 3,
            }
        };

        var advertisements = await _advertisementService
            .GetAdvertisementsAsync(request);

        return new BestAdvertisementsGroupResponse
        {
            Advertisements = advertisements.Data,
            LastSessionId = lastSession?.Id
        };
    }
}