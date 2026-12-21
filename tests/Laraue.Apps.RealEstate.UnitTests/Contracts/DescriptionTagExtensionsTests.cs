using Laraue.Apps.RealEstate.Contracts;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Contracts;

public class DescriptionTagExtensionsTests
{
    [Theory]
    [InlineData(DescriptionTags.NotBuiltYet, "not_built_yet")]
    [InlineData(DescriptionTags.UrgentSale, "urgent_sale")]
    [InlineData(DescriptionTags.RentedOut, "rented_out")]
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
    public void Risky_IsNotBuiltInstallmentsExtrasAndRentedOut()
    {
        Assert.Equal(
            ["not_built_yet", "installment_plan", "extras_priced_separately", "rented_out"],
            DescriptionTagExtensions.Risky.ToNames().OrderBy(x => x == "rented_out").ThenBy(x => x == "extras_priced_separately"));
        Assert.False(DescriptionTagExtensions.Risky.HasFlag(DescriptionTags.UrgentSale));
    }

    [Fact]
    public void ToRussianNames_ListsEveryTagSet()
    {
        Assert.Equal(["рассрочка", "от собственника"], (DescriptionTags.OwnerDirect | DescriptionTags.InstallmentPlan).ToRussianNames());
    }
}
