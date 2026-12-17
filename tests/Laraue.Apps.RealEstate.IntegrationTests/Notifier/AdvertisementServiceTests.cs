using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.DataAccess.Storage;
using Laraue.Core.DataAccess.Contracts;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Notifier;

[IntegrationTest]
public sealed class AdvertisementServiceTests : TestWithDatabase
{
    private readonly AdvertisementService _service;

    public AdvertisementServiceTests()
    {
        _service = new AdvertisementService(DbContext, new HousesService(DbContext));
        
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
            TotalPrice = 500_000,
            SourceId = "12",
            CityId = 1,
            FloorNumber = 1,
            RoomsCount = 2,
            Square = 30,
            TotalFloorsNumber = 5,
            RenovationRating = 5,
            ReadyAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
        });
        
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 02, 0, 0, 1, DateTimeKind.Utc),
            TotalPrice = 600_000,
            SourceId = "13",
            CityId = 1,
            FloorNumber = 3,
            RoomsCount = 2,
            Square = 35,
            TotalFloorsNumber = 5,
            RenovationRating = 6,
            ReadyAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
        });

        DbContext.SaveChanges();
    }

    [Fact]
    public async Task Advertisements_ShouldHasCorrectedPredictedPriceAsync()
    {
        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter()
                {
                    MaxDate = new DateTime(2022, 01, 02, 0, 0, 0, DateTimeKind.Utc),
                    MinDate = new DateTime(2022, 01, 01, 0, 0, 0, DateTimeKind.Utc),
                    SortOrderBy = SortOrder.Ascending,
                    SortBy = AdvertisementsSort.UpdatedAt,
                },
                Pagination = new PaginationData
                {
                    PerPage = 5,
                }
            });
        
        Assert.Single(results.Data);
    }
}