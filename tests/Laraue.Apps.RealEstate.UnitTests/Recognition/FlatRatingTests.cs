using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Prediction.AppServices;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

public class FlatRatingTests
{
    private static PhotoRecognition Photo(PhotoType type, int? grade) => new(type, grade);

    [Fact]
    public void Calculate_AveragesRoomsBeforeWeighting()
    {
        var rating = FlatRating.Calculate([
            Photo(PhotoType.Room, 6), Photo(PhotoType.Room, 6), Photo(PhotoType.Room, 6),
            Photo(PhotoType.Kitchen, 3), Photo(PhotoType.Irrelevant, null)]);

        // (2 * 3 + 1 * 6) / 3
        Assert.Equal(4m, rating.Grade);
        Assert.Equal(RatingConfidence.Medium, rating.Confidence);
        Assert.True(rating.IsDesign);
    }

    [Fact]
    public void Calculate_KitchenAndBathroom_GivesHighConfidence()
    {
        var rating = FlatRating.Calculate([
            Photo(PhotoType.Kitchen, 5), Photo(PhotoType.Bathroom, 4),
            Photo(PhotoType.Room, 5), Photo(PhotoType.Hallway, 4)]);

        Assert.Equal(4.5m, rating.Grade);
        Assert.Equal(RatingConfidence.High, rating.Confidence);
        Assert.False(rating.IsDesign);
    }

    [Fact]
    public void Calculate_WithoutRooms_HasNoGrade()
    {
        var rating = FlatRating.Calculate([Photo(PhotoType.FloorPlan, null), Photo(PhotoType.ViewOutside, null)]);

        Assert.Equal(new FlatRating(null, RatingConfidence.None, false), rating);
    }

    [Theory]
    [InlineData("White Frame", "New building", true)]
    [InlineData("Green frame", null, true)]
    [InlineData("Under renovation", "New building", true)]
    [InlineData("Newly renovated", "Under construction", true)]
    [InlineData("Not renovated", "Old built", false)]
    [InlineData("Newly renovated", "New building", false)]
    [InlineData(null, null, false)]
    public void IsUnfinished_TrustsTheSeller(string? condition, string? buildingStatus, bool expected)
    {
        Assert.Equal(expected, FlatRating.IsUnfinished(condition, buildingStatus));
    }

    [Fact]
    public void Calculate_WhenDescriptionSaysNotBuilt_LowersConfidenceAndKeepsGrade()
    {
        var photos = new[]
        {
            Photo(PhotoType.Kitchen, 5), Photo(PhotoType.Bathroom, 4),
            Photo(PhotoType.Room, 5), Photo(PhotoType.Hallway, 4),
        };

        var rating = FlatRating.Calculate(photos, DescriptionTags.NotBuiltYet | DescriptionTags.UrgentSale);

        Assert.Equal(4.5m, rating.Grade);
        Assert.Equal(RatingConfidence.Low, rating.Confidence);
        Assert.Equal(RatingConfidence.High, FlatRating.Calculate(photos, DescriptionTags.UrgentSale).Confidence);
    }
}
