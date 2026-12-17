using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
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
        _service = new AdvertisementService(DbContext);
        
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

    [Theory]
    [InlineData(SortOrder.Ascending, "12,13,14")]
    [InlineData(SortOrder.Descending, "13,12,14")]
    public async Task Advertisements_WithoutGrade_AreListedLastAsync(SortOrder order, string expected)
    {
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 03, 0, 0, 0, DateTimeKind.Utc),
            SourceId = "14",
            CityId = 1,
            Square = 40,
            ReadyAt = new DateTime(2022, 01, 03, 0, 0, 0, DateTimeKind.Utc),
        });
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SortBy = AdvertisementsSort.RenovationRating, SortOrderBy = order },
                Pagination = new PaginationData { PerPage = 5 },
            });

        Assert.Equal(expected.Split(','), results.Data.Select(x => x.SourceId));
    }

    [Theory]
    [InlineData("saburt", null, "20")]
    [InlineData("chavchavadze quiet", null, "20")]
    [InlineData("100%", null, "")]
    [InlineData(null, "Saburtalo", "20")]
    [InlineData(null, "Vake-Saburtalo", "20")]
    public async Task Advertisements_AreFoundByPlaceAsync(string? search, string? area, string expected)
    {
        var flat = Flat("20", pricePerMeter: 1000, grade: 4);
        flat.Street = "Chavchavadze Ave.";
        flat.ShortDescription = "A quiet flat";
        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SearchString = search, Areas = area is null ? null : [area] },
                Pagination = new PaginationData { PerPage = 10 },
            });

        Assert.Equal(
            expected.Split(',', StringSplitOptions.RemoveEmptyEntries),
            results.Data.Select(x => x.SourceId));
    }

    [Fact]
    public async Task Advertisements_AreComparedWithFlatsOfSamePlaceAndFinishAsync()
    {
        for (var i = 0; i < 6; i++)
        {
            DbContext.Advertisements.Add(Flat($"3{i}", pricePerMeter: 1000 + i * 100, grade: 4));
        }

        // a finish too far to be compared
        DbContext.Advertisements.Add(Flat("40", pricePerMeter: 9000, grade: 1));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { Areas = ["Saburtalo"] },
                Pagination = new PaginationData { PerPage = 10 },
            });

        var cheapest = results.Data.Single(x => x.SourceId == "30");
        Assert.Equal(5, cheapest.ComparedFlatsCount);
        Assert.Equal("Saburtalo", cheapest.ComparedArea);
        Assert.Equal(1300 * 50, cheapest.PredictedMarketPrice);
        Assert.Null(results.Data.Single(x => x.SourceId == "40").PredictedMarketPrice);
    }

    private static Advertisement Flat(string sourceId, decimal pricePerMeter, decimal grade)
    {
        var date = new DateTime(2022, 01, 05, 0, 0, 0, DateTimeKind.Utc);

        return new Advertisement
        {
            SourceId = sourceId,
            CityId = 1,
            District = "Vake-Saburtalo",
            Subdistrict = "Saburtalo",
            Square = 50,
            TotalPrice = pricePerMeter * 50,
            RenovationRating = grade,
            UpdatedAt = date,
            ReadyAt = date,
        };
    }
}
