using Laraue.Apps.RealEstate.Contracts;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Contracts;

public class DescriptionTagExtensionsTests
{
    [Theory]
    [InlineData(DescriptionTags.NotBuiltYet, "not_built_yet")]
    [InlineData(DescriptionTags.UrgentSale, "urgent_sale")]
    [InlineData(DescriptionTags.RentedOut, "rented_out")]
    [InlineData(DescriptionTags.NotAFlat, "not_a_flat")]
    [InlineData(DescriptionTags.AreaNotAllLiving, "area_not_all_living")]
    [InlineData(DescriptionTags.NoFlatInfo, "no_flat_info")]
    [InlineData(DescriptionTags.DeveloperListing, "developer_listing")]
    public void ToName_IsTheNameTheModelUses(DescriptionTags tag, string expected)
    {
        Assert.Equal(expected, tag.ToName());
    }

    [Fact]
    public void ToNames_ListsEveryTagSet()
    {
        Assert.Empty(DescriptionTags.None.ToNames());
        Assert.Equal(
            ["not_built_yet", "owner_direct"],
            (DescriptionTags.OwnerDirect | DescriptionTags.NotBuiltYet).ToNames());
    }

    [Fact]
    public void TryParse_KnownNames_GivesTheirFlags()
    {
        Assert.True(DescriptionTagExtensions.TryParse(["urgent_sale", "owner_direct"], out var tags));
        Assert.Equal(DescriptionTags.UrgentSale | DescriptionTags.OwnerDirect, tags);
        Assert.False(DescriptionTagExtensions.TryParse(["UrgentSale"], out _));
    }

    [Fact]
    public void Risky_IsEveryTagThatMakesThePriceOrTheFlatDoubtful()
    {
        Assert.Equal(
            [
                "area_not_all_living", "developer_listing", "extras_priced_separately", "installment_plan", "not_a_flat",
                "not_built_yet", "rented_out",
            ],
            DescriptionTagExtensions.Risky.ToNames().Order());
    }

    [Fact]
    public void NotComparable_IsAPartOfRisky()
    {
        Assert.Equal(
            ["area_not_all_living", "developer_listing", "not_a_flat", "rented_out"],
            DescriptionTagExtensions.NotComparable.ToNames().Order());
        Assert.True(DescriptionTagExtensions.Risky.HasFlag(DescriptionTagExtensions.NotComparable));
    }

    [Fact]
    public void ToRussianNames_HasANameForEveryTag()
    {
        var names = Enum.GetValues<DescriptionTags>().Aggregate((x, y) => x | y).ToRussianNames();

        Assert.Equal(11, names.Count);
        Assert.DoesNotContain(names, x => x.Contains('_'));
    }

    [Fact]
    public void ToRussianNames_ListsEveryTagSet()
    {
        Assert.Equal(["рассрочка", "от собственника"], (DescriptionTags.OwnerDirect | DescriptionTags.InstallmentPlan).ToRussianNames());
    }
}
