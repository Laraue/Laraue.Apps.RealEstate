using Laraue.Apps.RealEstate.Prediction.AppServices;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

/// <summary>
/// The expected values come from size_hints.py, which the model was trained with. In the order of the values: a size is
/// written, the listed area is written, it and a part of it are written, all sizes are below the listed area, two sizes
/// make the listed area, a size is above it, the largest part, a small flat, a large flat.
/// </summary>
public class SizeHintsTests
{
    [Theory]
    [InlineData("Bright rooms", 50, new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0 })]
    [InlineData("Flat of 50 m2", 50, new float[] { 1, 1, 0, 0, 0, 0, 0, 0, 0 })]
    [InlineData("Flat 61 m2 and a yard of 61 m2", 122, new float[] { 1, 0, 0, 1, 1, 0, 0.5f, 0, 0 })]
    [InlineData("Квартира 100 м², терраса 25 м²", 100, new float[] { 1, 1, 1, 0, 0, 0, 0.25f, 0, 0 })]
    [InlineData("ბინა 48 კვ.მ, ეზო 24 კვ. მ", 72, new float[] { 1, 0, 0, 1, 1, 0, 0.6666667f, 0, 0 })]
    [InlineData("ეზო 25 მ და 5 მეტრი", 100, new float[] { 1, 0, 0, 1, 0, 0, 0.25f, 0, 0 })]
    [InlineData("80 SQ.M and 12,5 m2", 25, new float[] { 1, 0, 0, 0, 0, 1, 0.5f, 1, 0 })]
    [InlineData("200 m2", 200, new float[] { 1, 1, 0, 0, 0, 0, 0, 0, 1 })]
    [InlineData("Balcony 2 m2, land 5000 m2", 50, new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0 })]
    [InlineData("Flat of 50 m2", 0, new float[] { 1, 0, 0, 0, 0, 0, 0, 1, 0 })]
    public void Calculate_ShouldGiveTheValuesOfTheTraining(string text, double square, float[] expected)
    {
        Assert.Equal(expected, SizeHints.Calculate(text, (decimal)square));
    }
}
