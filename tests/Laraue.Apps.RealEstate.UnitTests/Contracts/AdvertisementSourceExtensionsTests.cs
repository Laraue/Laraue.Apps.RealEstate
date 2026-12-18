using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Contracts.Extensions;

namespace Laraue.Apps.RealEstate.UnitTests.Contracts;

public class AdvertisementSourceExtensionsTests
{
    [Theory]
    [InlineData(AdvertisementSource.SsGe, "ss.ge")]
    [InlineData(AdvertisementSource.TbilisiRent, "tbilisi-rent.ge")]
    public void GetDisplayName_ReturnsSiteName_WhenSourceIsKnown(AdvertisementSource source, string expected)
    {
        Assert.Equal(expected, source.GetDisplayName());
    }

    [Fact]
    public void GetDisplayName_ShouldCoverEverySource_WhenSourceIsAdded()
    {
        foreach (var source in Enum.GetValues<AdvertisementSource>())
        {
            Assert.False(string.IsNullOrEmpty(source.GetDisplayName()));
            Assert.StartsWith("https://", source.GetAbsoluteUrl());
        }
    }
}
