using Laraue.Apps.RealEstate.Prediction.AppServices;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

public class DeveloperListingTests
{
    [Theory]
    [InlineData(0, null, null, true)]
    [InlineData(0, "", " ", true)]
    [InlineData(3, null, null, false)]
    [InlineData(0, "Newly renovated", null, false)]
    [InlineData(0, null, "New building", false)]
    public void Matches_OnlyWhenFloorConditionAndBuildingStatusAreAllEmpty(
        int floorNumber, string? condition, string? buildingStatus, bool expected)
    {
        Assert.Equal(expected, DeveloperListing.Matches(floorNumber, condition, buildingStatus));
    }
}
