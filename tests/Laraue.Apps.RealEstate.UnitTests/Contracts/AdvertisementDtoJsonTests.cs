using System.Text.Json;
using Laraue.Apps.RealEstate.Contracts;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Contracts;

public class AdvertisementDtoJsonTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static AdvertisementDto Flat(DescriptionTags tags) => new()
    {
        Id = 1,
        SourceId = "1",
        SourceType = AdvertisementSource.SsGe,
        SourceName = "ss.ge",
        Link = "https://example.com/1",
        Square = 50,
        RoomsCount = 2,
        FloorNumber = 2,
        TotalFloorsNumber = 9,
        TotalPrice = 100_000,
        SquareMeterPrice = 2_000,
        RenovationRating = 4.5m,
        RatingConfidence = RatingConfidence.Medium,
        IsDesign = false,
        IsTextAnalyzed = true,
        TextTags = tags,
        UpdatedAt = DateTime.UnixEpoch,
        CrawledAt = DateTime.UnixEpoch,
        FirstTimeCrawledAt = DateTime.UnixEpoch,
        ShortDescription = null,
        HouseId = null,
        HouseNumber = null,
        Address = null,
        CityName = null,
        District = null,
        Subdistrict = null,
        PublishedAt = null,
        Condition = null,
        BuildingStatus = null,
        MetroStations = [],
        Images = [],
    };

    [Fact]
    public void Serialize_ShowsTagsByNameAndNotTheirBits()
    {
        var json = JsonSerializer.SerializeToElement(Flat(DescriptionTags.UrgentSale | DescriptionTags.RentedOut), Web);

        Assert.Equal(
            ["urgent_sale", "rented_out"],
            json.GetProperty("tags").EnumerateArray().Select(x => x.GetString()).Order().Reverse());
        Assert.True(json.GetProperty("isTextAnalyzed").GetBoolean());
        Assert.False(json.TryGetProperty("textTags", out _));
    }

    [Fact]
    public void Deserialize_ReadsWhatWasSerialized()
    {
        var json = JsonSerializer.Serialize(Flat(DescriptionTags.OwnerDirect), Web);

        var flat = JsonSerializer.Deserialize<AdvertisementDto>(json, Web);

        Assert.Equal(1, flat!.Id);
        Assert.True(flat.IsTextAnalyzed);
    }
}
