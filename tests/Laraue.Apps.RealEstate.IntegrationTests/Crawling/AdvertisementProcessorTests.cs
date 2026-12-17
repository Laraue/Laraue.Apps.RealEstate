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
}
