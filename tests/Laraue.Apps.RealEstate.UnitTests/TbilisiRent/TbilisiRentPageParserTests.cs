using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;
using Laraue.Apps.RealEstate.Prediction.AppServices;

namespace Laraue.Apps.RealEstate.UnitTests.TbilisiRent;

public class TbilisiRentPageParserTests
{
    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "html", name));

    [Fact]
    public void ParseSitemap_ReturnsFlatIdsOnce_WhenSitemapHasOtherPages()
    {
        var ids = TbilisiRentPageParser.ParseSitemap(Read("tbilisirent-sitemap.xml"));

        Assert.Equal([900001L, 900003L], ids);
    }

    [Fact]
    public void ParseDetail_ReturnsAllFields_WhenPageIsSale()
    {
        var page = TbilisiRentPageParser.ParseDetail(Read("tbilisirent-sale.html"));

        Assert.True(page.IsSale);
        var flat = page.Advertisement!;
        Assert.Equal(("900001", "/details?id=900001"), (flat.Id, flat.Link));
        Assert.Equal((125000m, Currency.Usd), (flat.TotalPrice, flat.Currency));
        Assert.Equal(72.5m, flat.Square);
        Assert.Equal(3, flat.RoomsCount);
        Assert.Equal((7, 9), (flat.FloorNumber, flat.TotalFloorsNumber));
        Assert.Equal(new DateTime(2026, 12, 8, 11, 57, 14, DateTimeKind.Utc), flat.PublishedAt);
        Assert.Equal(flat.PublishedAt, flat.UpdatedAt);
        Assert.Equal(
            ["https://tbilisi-rent.ge/uploads/900001_aaa.webp", "https://tbilisi-rent.ge/uploads/900001_bbb.webp"],
            flat.ImageLinks);
        Assert.Equal(("Самгори", "Тестовая ул., 10"), (flat.District, flat.Street));
        Assert.Equal(41.7, flat.Latitude);
        Assert.Equal(("Новый ремонт", "Новостройка"), (flat.Condition, flat.BuildingStatus));
        var stop = Assert.Single(flat.TransportStops);
        Assert.Equal(("Варкетили", 12), (stop.Name, stop.Minutes));
    }

    [Fact]
    public void ParseDetail_MasksPhones_WhenDescriptionHasThem()
    {
        var flat = TbilisiRentPageParser.ParseDetail(Read("tbilisirent-sale.html")).Advertisement!;

        Assert.Equal("Продается квартира, звоните [phone] или 20 лет", flat.ShortDescription);
    }

    [Fact]
    public void ParseDetail_ReturnsNoFlat_WhenPageIsRental()
    {
        var page = TbilisiRentPageParser.ParseDetail(Read("tbilisirent-rental.html"));

        Assert.False(page.IsSale);
        Assert.Null(page.Advertisement);
    }

    [Fact]
    public void ParseDetail_ReturnsNoFlat_WhenListingIsNotActive()
    {
        var page = TbilisiRentPageParser.ParseDetail(Read("tbilisirent-inactive.html"));

        Assert.True(page.IsSale);
        Assert.Null(page.Advertisement);
    }

    [Fact]
    public void ParseDetail_DropsNotSpecifiedValues_WhenSellerLeftThemOut()
    {
        var flat = TbilisiRentPageParser.ParseDetail(Read("tbilisirent-frame.html")).Advertisement!;

        Assert.Equal("Черный каркас", flat.Condition);
        Assert.Null(flat.BuildingStatus);
        Assert.Empty(flat.TransportStops);
    }

    [Fact]
    public void ParseDetail_Throws_WhenPageHasNoData()
    {
        Assert.Throws<FormatException>(() => TbilisiRentPageParser.ParseDetail("<html></html>"));
    }

    [Fact]
    public void IsUnfinished_ReturnsTrue_WhenConditionIsFrameInRussian()
    {
        Assert.True(FlatRating.IsUnfinished("Зеленый каркас", null));
        Assert.False(FlatRating.IsUnfinished("Новый ремонт", "Новостройка"));
    }
}
