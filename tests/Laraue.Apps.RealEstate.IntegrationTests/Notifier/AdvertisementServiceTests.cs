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

    [Fact]
    public async Task FindAdvertisement_ShownFlat_IsFoundAsync()
    {
        var id = await AddAsync("20", readyAt: Ready, deletedAt: null);

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.Found, result.Status);
        Assert.Equal(id, result.Advertisement?.Id);
    }

    [Fact]
    public async Task FindAdvertisement_RemovedFlat_IsGoneAsync()
    {
        var id = await AddAsync("21", readyAt: Ready, deletedAt: Ready.AddDays(1));

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.Gone, result.Status);
        Assert.Null(result.Advertisement);
    }

    [Fact]
    public async Task FindAdvertisement_FlatNotGradedYet_IsNotFoundAsync()
    {
        var id = await AddAsync("22", readyAt: null, deletedAt: null);

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task FindAdvertisement_UnknownId_IsNotFoundAsync()
    {
        var result = await _service.FindAdvertisementAsync(long.MaxValue);

        Assert.Equal(AdvertisementLookupStatus.NotFound, result.Status);
        Assert.Null(result.Advertisement);
    }

    [Fact]
    public async Task Sitemap_ListsShownFlatsOnly_InIdOrderAsync()
    {
        var removed = await AddAsync("30", readyAt: Ready, deletedAt: Ready.AddDays(1));
        var notReady = await AddAsync("31", readyAt: null, deletedAt: null);
        var shown = await AddAsync("32", readyAt: Ready, deletedAt: null, district: "Vake", square: 64.46m);

        var result = await _service.GetSitemapAsync();

        Assert.DoesNotContain(result, x => x.Id == removed || x.Id == notReady);
        Assert.Equal(result.Select(x => x.Id).Order().ToArray(), result.Select(x => x.Id).ToArray());
        var item = Assert.Single(result, x => x.Id == shown);
        Assert.Equal("Vake", item.District);
        Assert.Equal(64.5m, item.Square);
        Assert.Equal(3, result.Count);
    }

    private static readonly DateTime Ready = new(2022, 01, 05, 0, 0, 0, DateTimeKind.Utc);

    private async Task<long> AddAsync(
        string sourceId,
        DateTime? readyAt,
        DateTime? deletedAt,
        string? district = null,
        decimal square = 40)
    {
        var advertisement = new Advertisement
        {
            UpdatedAt = Ready,
            SourceId = sourceId,
            CityId = 1,
            Square = square,
            District = district,
            ReadyAt = readyAt,
            DeletedAt = deletedAt,
        };
        DbContext.Advertisements.Add(advertisement);
        await DbContext.SaveChangesAsync();

        return advertisement.Id;
    }
}
