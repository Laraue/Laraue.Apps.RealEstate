using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.AppServices;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Core.DateTime.Services.Impl;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Crawling;

[IntegrationTest]
public class AdvertisementProcessorTests : TestWithDatabase
{
    private static readonly Advertisement Flat = new()
    {
        Id = "1",
        Link = "/en/real-estate/flat-1",
        TotalPrice = 100_000,
        ListedPrice = 270_000,
        Currency = Currency.Gel,
        Square = 50,
        FloorNumber = 2,
        TotalFloorsNumber = 9,
        RoomsCount = 2,
        UpdatedAt = new DateTime(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc),
        ImageLinks = ["https://link1", "https://link2"],
        TransportStops = [new TransportStop { Name = "Rustaveli", Minutes = 10, DistanceType = DistanceType.Foot }],
        Street = "tskneti hwy",
        HouseNumber = "51A",
    };

    private Task<long[]> ProcessAsync(params Advertisement[] flats)
    {
        return new AdvertisementProcessor(DbContext, new DateTimeProvider())
            .ProcessAsync(flats, AdvertisementSource.SsGe, cityId: 1);
    }

    [Fact]
    public async Task Process_NewFlat_IsSavedWithRelations()
    {
        await ProcessAsync(Flat, Flat with { Id = "2", ImageLinks = ["https://link1"] });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements
            .Include(x => x.LinkedImages)
            .Include(x => x.TransportStops)
            .SingleAsync(x => x.SourceId == "1");

        Assert.Equal((100_000m, 270_000m, Currency.Gel), (saved.TotalPrice, saved.ListedPrice, saved.Currency));
        Assert.Equal(1, saved.CityId);
        Assert.Equal(2, saved.LinkedImages.Count);
        Assert.Equal(10, Assert.Single(saved.TransportStops).DistanceInMinutes);

        var house = await DbContext.Houses.Include(x => x.Street).SingleAsync();
        Assert.Equal(("tskneti hwy", "51a"), (house.Street.Name, house.Number));
        Assert.Equal(house.Id, saved.HouseId);
        Assert.Equal(1, await DbContext.TransportStops.CountAsync());
        Assert.Equal(2, await DbContext.Images.CountAsync());
    }

    [Fact]
    public async Task Process_KnownFlat_IsUpdated()
    {
        await ProcessAsync(Flat);

        await ProcessAsync(Flat with
        {
            TotalPrice = 90_000,
            ImageLinks = ["https://link2", "https://link3"],
            TransportStops = [],
            HouseNumber = null,
        });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements
            .Include(x => x.LinkedImages).ThenInclude(x => x.Image)
            .Include(x => x.TransportStops)
            .SingleAsync();

        Assert.Equal(90_000, saved.TotalPrice);
        Assert.Equal(["https://link2", "https://link3"], saved.LinkedImages.Select(x => x.Image.Url).Order());
        Assert.Empty(saved.TransportStops);
        Assert.Null(saved.HouseId);
        Assert.Equal("tskneti hwy", saved.Street);
    }
    [Fact]
    public async Task Process_FlatWithRussianArea_IsSavedWithEnglishDistrictAndSubdistrict()
    {
        await ProcessAsync(Flat with { District = "Сабуртало" }, Flat with { Id = "2", District = "Vake-Saburtalo", Subdistrict = "Saburtalo" });
        DbContext.ChangeTracker.Clear();

        var areas = await DbContext.Advertisements.Select(x => new { x.District, x.Subdistrict }).Distinct().ToArrayAsync();

        Assert.Equal(("Vake-Saburtalo", "Saburtalo"), (Assert.Single(areas).District, areas[0].Subdistrict));
    }

    [Fact]
    public async Task Process_KnownFlatWithSameDescription_KeepsTextTags()
    {
        await ProcessAsync(Flat with { ShortDescription = "Urgent sale" });
        await MarkTextAnalyzedAsync();

        await ProcessAsync(Flat with { ShortDescription = "Urgent sale", TotalPrice = 90_000 });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(DescriptionTags.UrgentSale, saved.TextTags);
        Assert.NotNull(saved.TextAnalyzedAt);
        Assert.Equal(1, saved.TextModelVersion);
    }

    [Fact]
    public async Task Process_KnownFlatWithChangedDescription_ResetsTextTags()
    {
        await ProcessAsync(Flat with { ShortDescription = "Urgent sale" });
        await MarkTextAnalyzedAsync();

        await ProcessAsync(Flat with { ShortDescription = "Rented out" });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(DescriptionTags.None, saved.TextTags);
        Assert.Null(saved.TextAnalyzedAt);
        Assert.Null(saved.TextModelVersion);
    }

    [Fact]
    public async Task Process_KnownFlatWithChangedArea_ResetsTextTags()
    {
        await ProcessAsync(Flat with { ShortDescription = "Urgent sale" });
        await MarkTextAnalyzedAsync();

        await ProcessAsync(Flat with { ShortDescription = "Urgent sale", Square = 60 });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements.SingleAsync();
        Assert.Equal(60, saved.Square);
        Assert.Equal(DescriptionTags.None, saved.TextTags);
        Assert.Null(saved.TextAnalyzedAt);
        Assert.Null(saved.TextModelVersion);
    }

    [Theory]
    [InlineData(0, "Newly renovated", "New building")]
    [InlineData(2, "Old renovated", "New building")]
    [InlineData(2, "Newly renovated", "Old built")]
    public async Task Process_KnownFlatWithChangedFloorConditionOrBuilding_ResetsTextTags(
        int floorNumber, string condition, string buildingStatus)
    {
        var flat = Flat with { ShortDescription = "Urgent sale", Condition = "Newly renovated", BuildingStatus = "New building" };
        await ProcessAsync(flat);
        await MarkTextAnalyzedAsync();

        await ProcessAsync(flat with { FloorNumber = floorNumber, Condition = condition, BuildingStatus = buildingStatus });
        DbContext.ChangeTracker.Clear();

        var saved = await DbContext.Advertisements.SingleAsync();
        Assert.Equal((floorNumber, condition, buildingStatus), (saved.FloorNumber, saved.Condition, saved.BuildingStatus));
        Assert.Equal(DescriptionTags.None, saved.TextTags);
        Assert.Null(saved.TextAnalyzedAt);
        Assert.Null(saved.TextModelVersion);
    }

    private async Task MarkTextAnalyzedAsync()
    {
        await DbContext.Advertisements.ExecuteUpdateAsync(update => update
            .SetProperty(x => x.TextTags, DescriptionTags.UrgentSale)
            .SetProperty(x => x.TextAnalyzedAt, DateTime.UtcNow)
            .SetProperty(x => x.TextModelVersion, 1));
        DbContext.ChangeTracker.Clear();
    }
}
