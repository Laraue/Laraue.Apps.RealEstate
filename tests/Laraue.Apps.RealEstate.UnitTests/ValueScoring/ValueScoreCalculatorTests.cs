using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ValueScoring;

public class ValueScoreCalculatorTests
{
    [Theory]
    // the best grade at the biggest discount is the best flat
    [InlineData(6, 70, 100, 1)]
    // the worst grade at the biggest surcharge is the worst
    [InlineData(0, 130, 100, 0)]
    // the price of similar flats gives half of the price part
    [InlineData(6, 100, 100, 0.75)]
    [InlineData(0, 100, 100, 0.25)]
    // a good grade at the market price is as good as a plain flat at the biggest discount
    [InlineData(3, 70, 100, 0.75)]
    public void Score_ShouldWeighGradeAndPriceEqually_WhenSimilarFlatsHaveAPrice(
        decimal grade, decimal price, decimal similarPrice, decimal expected)
    {
        Assert.Equal(expected, ValueScoreCalculator.Score(grade, price, similarPrice));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(51)]
    public void Score_ShouldNotGrow_WhenPriceIsBelowTheBiggestDiscount(decimal price)
    {
        Assert.Equal(1, ValueScoreCalculator.Score(6, price, 100));
    }

    [Theory]
    [InlineData(50)]
    [InlineData(30)]
    [InlineData(1)]
    public void Score_ShouldBeNull_WhenPriceIsSuspiciouslyLow(decimal price)
    {
        Assert.Null(ValueScoreCalculator.Score(6, price, 100));
    }

    [Theory]
    [InlineData(130)]
    [InlineData(500)]
    public void Score_ShouldNotFall_WhenPriceIsAboveTheBiggestSurcharge(decimal price)
    {
        Assert.Equal(0.5m, ValueScoreCalculator.Score(6, price, 100));
    }

    [Fact]
    public void Score_ShouldBeNull_WhenSimilarFlatsHaveNoPrice()
    {
        Assert.Null(ValueScoreCalculator.Score(5, 100, 0));
    }

    [Fact]
    public void Score_ShouldPreferTheCheaperFlat_WhenGradesAreEqual()
    {
        Assert.True(
            ValueScoreCalculator.Score(4, 90, 100) > ValueScoreCalculator.Score(4, 110, 100));
    }
}
