using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Telegram;

public class SiteLinksTests
{
    // the expected addresses are what flatPath of the site's urls.ts gives for the same flats
    [Theory]
    [InlineData(12, 2, 52.4, "Сабуртало", "12-2-room-apartment-saburtalo-52m2")]
    [InlineData(7, 0, 30.5, "Диди Дигоми", "7-studio-didi-digomi-31m2")]
    [InlineData(9, 5, 120, null, "9-5-room-apartment-120m2")]
    [InlineData(3, 1, 44.5, "Вашлиджвари (Нуцубидзе)", "3-1-room-apartment-vashlidzhvari-nutsubidze-45m2")]
    [InlineData(5, 3, 61, "Глданский массив «Мухиани»", "5-3-room-apartment-gldanskiy-massiv-mukhiani-61m2")]
    public void ForFlat_ShouldGiveTheAddressOfTheSite_WhenFlatIsPassed(
        long id,
        int rooms,
        double square,
        string? district,
        string expectedSlug)
    {
        var link = SiteLinks.ForFlat(CreateFlat(id, rooms, (decimal)square, district), BotLanguage.Russian);

        Assert.Equal($"https://apartments.laraue.com/ru/flat/{expectedSlug}?utm_source=telegram", link);
    }

    [Fact]
    public void ForFlat_ShouldHaveNoLanguageInTheAddress_WhenLanguageIsEnglish()
    {
        var link = SiteLinks.ForFlat(CreateFlat(12, 2, 52, "Сабуртало"), BotLanguage.English);

        Assert.StartsWith("https://apartments.laraue.com/flat/12-", link);
    }

    [Fact]
    public void ForSearch_ShouldSendPricesInThousands_WhenBudgetIsSet()
    {
        var search = new FlatSearch { RoomsCount = 2, MinPrice = 50_000, MaxPrice = 80_000 };

        Assert.Equal(
            "https://apartments.laraue.com/ka/tbilisi?rooms=2&minPrice=50&maxPrice=80&utm_source=telegram",
            SiteLinks.ForSearch(search, BotLanguage.Georgian));
    }

    [Fact]
    public void ForSearch_ShouldHaveNoFilters_WhenAnythingFits()
    {
        Assert.Equal(
            "https://apartments.laraue.com/tbilisi?utm_source=telegram",
            SiteLinks.ForSearch(new FlatSearch(), BotLanguage.English));
    }

    [Theory]
    [InlineData(BotLanguage.English, "Didi Digomi")]
    [InlineData(BotLanguage.Georgian, "Didi Digomi")]
    [InlineData(BotLanguage.Russian, "Диди Дигоми")]
    public void DistrictLabel_ShouldBeReadable_WhenLanguageIsNotRussian(BotLanguage language, string expected)
    {
        Assert.Equal(expected, SiteLinks.DistrictLabel("Диди Дигоми", language));
    }

    private static AdvertisementDto CreateFlat(long id, int rooms, decimal square, string? district)
    {
        return new AdvertisementDto
        {
            Id = id,
            RoomsCount = rooms,
            Square = square,
            District = district,
            SourceId = "1",
            SourceType = default,
            SourceName = "",
            Link = "",
            FloorNumber = 1,
            TotalFloorsNumber = 1,
            TotalPrice = 1,
            SquareMeterPrice = 1,
            RenovationRating = null,
            RatingConfidence = default,
            IsDesign = false,
            IsTextAnalyzed = true,
            UpdatedAt = default,
            CrawledAt = default,
            FirstTimeCrawledAt = default,
            ShortDescription = null,
            HouseId = null,
            HouseNumber = null,
            Address = null,
            CityName = null,
            Subdistrict = null,
            PublishedAt = null,
            Condition = null,
            BuildingStatus = null,
            MetroStations = [],
            Images = [],
        };
    }
}
