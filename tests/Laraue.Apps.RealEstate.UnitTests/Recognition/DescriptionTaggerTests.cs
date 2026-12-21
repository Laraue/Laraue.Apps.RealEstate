using Laraue.Apps.RealEstate.Prediction.AppServices;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

public class DescriptionTaggerTests
{
    [Theory]
    [InlineData("a  b", "a b")]
    [InlineData("a\n\n  b\t c", "a b c")]
    [InlineData("  a ", " a ")]
    [InlineData("a\u00a0 b", "a b")]
    [InlineData("", "")]
    public void Normalize_WhitespaceRuns_BecomeOneSpace(string text, string expected)
    {
        Assert.Equal(expected, DescriptionTagger.Normalize(text));
    }

    [Fact]
    public void Normalize_LongText_IsCutAfterCollapsing()
    {
        var text = new string('a', 1999) + "   " + new string('b', 100);

        // 1999 letters and the one space that the three became
        Assert.Equal(new string('a', 1999) + " ", DescriptionTagger.Normalize(text));
    }

    [Fact]
    public void Normalize_CharactersOutsideTheBasicPlane_AreCountedOnce()
    {
        // the model was trained on characters, not on UTF-16 units: a pair is one character
        var text = string.Concat(Enumerable.Repeat("😀", 2001));

        Assert.Equal(2000, DescriptionTagger.Normalize(text).Length / 2);
    }
}
