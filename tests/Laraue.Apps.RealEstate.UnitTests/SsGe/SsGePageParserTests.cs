using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;
using Laraue.Apps.RealEstate.Crawling.Contracts;

namespace Laraue.Apps.RealEstate.UnitTests.SsGe;

public class SsGePageParserTests
{
    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "html", name));

    [Fact]
    public void ParseList_ReadsTheTimeTheFlatWasOrderedAt_WhenListHasIt()
    {
        var html = Read("ssge-list.html").Replace(
            "\"createDate\": \"2026-12-01T12:00:00+04:00\"",
            "\"orderDate\": \"2026-12-20T13:00:40.3553518+04:00\", \"createDate\": \"2026-12-01T12:00:00+04:00\"");

        var items = SsGePageParser.ParseList(html);

        Assert.Equal(new DateTime(2026, 12, 20, 9, 0, 40, DateTimeKind.Utc).AddTicks(3553518), items[0].OrderedAt);
    }

    [Fact]
    public void ParseList_ReturnsNoOrderedAt_WhenListHasNoDate()
    {
        Assert.All(SsGePageParser.ParseList(Read("ssge-list.html")), item => Assert.Null(item.OrderedAt));
    }

    [Fact]
    public void ParseList_ReturnsFlatsWithListedPrices()
    {
        var items = SsGePageParser.ParseList(Read("ssge-list.html"));

        Assert.Equal(3, items.Length);
        Assert.Equal("100", items[0].Id);
        Assert.Equal("/en/real-estate/2-room-Flat-For-Sale-Vake-100", items[0].Link);
        Assert.Equal((Currency.Usd, 120000m), (items[0].Currency, items[0].ListedPrice));
        Assert.Equal((Currency.Gel, 200000m), (items[1].Currency, items[1].ListedPrice));
        Assert.Equal(45.5m, items[1].Square);
        Assert.Null(items[2].ListedPrice);
    }

    [Fact]
    public void ParseDetail_ReturnsAllFields()
    {
        var item = SsGePageParser.ParseList(Read("ssge-list.html"))[0];

        var flat = SsGePageParser.ParseDetail(Read("ssge-flat.html"), item)!;

        Assert.Equal(120000m, flat.TotalPrice);
        Assert.Equal(57m, flat.Square);
        Assert.Equal(3, flat.RoomsCount);
        Assert.Equal((8, 19), (flat.FloorNumber, flat.TotalFloorsNumber));
        Assert.Equal(new DateTime(2026, 12, 10, 6, 30, 0, DateTimeKind.Utc), flat.UpdatedAt);
        Assert.Equal(["https://static.ss.ge/1.jpg", "https://static.ss.ge/2.jpg"], flat.ImageLinks);
        Assert.Equal(("Vake-Saburtalo", "Bagebi"), (flat.District, flat.Subdistrict));
        Assert.Equal(("tskneti hwy", "51"), (flat.Street, flat.HouseNumber));
        Assert.Equal(41.71, flat.Latitude);
        Assert.Equal(("Newly renovated", "New building"), (flat.Condition, flat.BuildingStatus));
        var stop = Assert.Single(flat.TransportStops);
        Assert.Equal(("Tavisuplebis Moedani", 5), (stop.Name, stop.Minutes));
    }

    [Fact]
    public void ParseDetail_HidesPhonesInDescription()
    {
        var item = SsGePageParser.ParseList(Read("ssge-list.html"))[0];

        var flat = SsGePageParser.ParseDetail(Read("ssge-flat.html"), item)!;

        Assert.Equal("Flat for sale. Call [phone], floor 8.", flat.ShortDescription);
    }

    private static Advertisement? ParseWithDescription(string description)
    {
        var page = Read("ssge-flat.html");
        var data = Regex.Match(page, "(<script id=\"__NEXT_DATA__\"[^>]*>)(.*?)(</script>)", RegexOptions.Singleline);
        var json = JsonNode.Parse(data.Groups[2].Value)!;
        json["props"]!["pageProps"]!["applicationData"]!["description"] = JsonNode.Parse(description);
        page = page.Replace(data.Value, data.Groups[1].Value + json.ToJsonString() + data.Groups[3].Value);

        return SsGePageParser.ParseDetail(page, SsGePageParser.ParseList(Read("ssge-list.html"))[0]);
    }

    [Fact]
    public void ParseDetail_ShouldSavePlainText_WhenDescriptionIsHtml()
    {
        var flat = ParseWithDescription("""{"en":"<p>Flat for sale.</p><p>Call <b>599 12</b> <b>34 56 78</b></p>"}""")!;

        Assert.Equal("Flat for sale.\nCall [phone]", flat.ShortDescription);
    }

    [Fact]
    public void ParseDetail_ShouldTakeAnotherLanguage_WhenTheFirstHoldsOnlyEmptyHtml()
    {
        var flat = ParseWithDescription("""{"ru":"<p><br></p>","en":"Flat for sale"}""")!;

        Assert.Equal("Flat for sale", flat.ShortDescription);
    }

    [Fact]
    public void ParseDetail_ShouldHaveNoDescription_WhenHtmlIsEmpty()
    {
        Assert.Null(ParseWithDescription("""{"en":"<p class=\"MsoNormal\"><br></p>"}""")!.ShortDescription);
    }

    [Fact]
    public void ParseDetail_WithoutPrice_ReturnsNull()
    {
        var item = SsGePageParser.ParseList(Read("ssge-list.html"))[2];

        Assert.Null(SsGePageParser.ParseDetail(Read("ssge-flat.html"), item));
    }

    private static string PageWith(string pageProps) =>
        $$$"""<script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{{{pageProps}}}}}</script>""";

    [Fact]
    public void ParseList_ShouldThrowSiteRefused_WhenRequestsAreRateLimited()
    {
        Assert.Throws<SiteRefusedException>(() => SsGePageParser.ParseList(PageWith("""{"rateLimited":true}""")));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"rateLimited":false}""")]
    public void ParseList_ShouldThrowKeyNotFound_WhenListIsMissingWithoutRateLimit(string pageProps)
    {
        Assert.Throws<KeyNotFoundException>(() => SsGePageParser.ParseList(PageWith(pageProps)));
    }

    [Fact]
    public void ParseDetail_ShouldThrowSiteRefused_WhenRequestsAreRateLimited()
    {
        var item = SsGePageParser.ParseList(Read("ssge-list.html"))[0];

        Assert.Throws<SiteRefusedException>(
            () => SsGePageParser.ParseDetail(PageWith("""{"rateLimited":true}"""), item));
    }

    [Fact]
    public void ParseDetail_ShouldReturnNull_WhenFlatIsMissingWithoutRateLimit()
    {
        var item = SsGePageParser.ParseList(Read("ssge-list.html"))[0];

        Assert.Null(SsGePageParser.ParseDetail(PageWith("{}"), item));
    }
}
