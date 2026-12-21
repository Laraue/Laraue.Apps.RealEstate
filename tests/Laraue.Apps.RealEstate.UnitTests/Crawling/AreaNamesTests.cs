using Laraue.Apps.RealEstate.Crawling.AppServices;

namespace Laraue.Apps.RealEstate.UnitTests.Crawling;

public class AreaNamesTests
{
    [Theory]
    [InlineData("Сабуртало", "Vake-Saburtalo", "Saburtalo")]
    [InlineData("Диди Дигоми", "Vake-Saburtalo", "Didi digomi")]
    [InlineData("Дигоми", "Didube-Chugureti", "Digomi")]
    [InlineData("Дигоми Массив", "Vake-Saburtalo", "Digomi 1 - 9")]
    [InlineData("Ортачала", "Isani-Samgori", "Ortachala")]
    [InlineData("Мтацминда", "Old Tbilisi", "Mtatsminda")]
    [InlineData("Глдани", "Gldani-Nadzaladevi", "Gldani")]
    [InlineData(" ваке ", "Vake-Saburtalo", "Vake")]
    public void Normalize_ReturnsEnglishNames_WhenAreaIsRussian(string district, string expectedDistrict, string expectedSubdistrict)
    {
        var area = AreaNames.Normalize(district, null);

        Assert.Equal((expectedDistrict, expectedSubdistrict), (area.District, area.Subdistrict));
    }

    [Theory]
    [InlineData("Крцаниси")]
    [InlineData("За городом")]
    [InlineData("Saburtalo")]
    public void Normalize_KeepsTheName_WhenAreaIsNotKnown(string district)
    {
        var area = AreaNames.Normalize(district, null);

        Assert.Equal((district, null), (area.District, area.Subdistrict));
    }

    [Fact]
    public void Normalize_KeepsBothLevels_WhenSubdistrictIsSet()
    {
        var area = AreaNames.Normalize("Vake-Saburtalo", "Vake");

        Assert.Equal(("Vake-Saburtalo", "Vake"), (area.District, area.Subdistrict));
    }

    [Fact]
    public void Normalize_ReturnsNothing_WhenThereIsNoArea()
    {
        var area = AreaNames.Normalize(null, null);

        Assert.Equal((null, null), (area.District, area.Subdistrict));
    }
}
