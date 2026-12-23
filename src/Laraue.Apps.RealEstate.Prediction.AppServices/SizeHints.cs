using System.Globalization;
using System.Text.RegularExpressions;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// Numbers that compare the sizes written in a description with the listed area of the flat. The model gets them next to
/// the text, because the text alone does not say that "61 m2" is only half of what is listed. They repeat
/// size_hints.py used in training: a different rule or order changes the probabilities.
/// </summary>
public static partial class SizeHints
{
    /// <summary>The number of values the model expects.</summary>
    public const int Count = 9;

    private const double SmallestSize = 3;
    private const double LargestSize = 1000;
    private const double SmallestPart = 0.13;
    private const double LargestPart = 0.87;
    private const double SizeAboveListed = 1.13;
    private const double SameShare = 0.03;
    private const double SmallFlat = 30;
    private const double LargeFlat = 150;

    /// <param name="text">The text after <see cref="DescriptionTagger.Normalize"/>.</param>
    /// <param name="square">The listed area in square meters.</param>
    public static float[] Calculate(string text, decimal square)
    {
        var area = (double)square;
        var sizes = SizeRegex().Matches(text)
            .Select(x => double.Parse(x.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture))
            .Where(x => x is >= SmallestSize and <= LargestSize)
            .ToArray();
        // the sizes as shares of the listed area: 0.5 is a half of it
        var shares = area > 0 ? sizes.Select(x => x / area).ToArray() : [];
        var parts = shares.Where(x => x is >= SmallestPart and <= LargestPart).ToArray();
        var isListedAreaInText = shares.Any(IsWhole);

        return
        [
            ToFloat(sizes.Length > 0),
            ToFloat(isListedAreaInText),
            ToFloat(isListedAreaInText && parts.Length > 0),
            ToFloat(shares.Length > 0 && shares.Max() < LargestPart),
            ToFloat(HasTwoThatMakeWhole(shares)),
            ToFloat(shares.Any(x => x > SizeAboveListed)),
            (float)parts.DefaultIfEmpty(0).Max(),
            ToFloat(area < SmallFlat),
            ToFloat(area > LargeFlat),
        ];
    }

    private static bool HasTwoThatMakeWhole(double[] shares)
    {
        for (var i = 0; i < shares.Length; i++)
        {
            for (var j = i + 1; j < shares.Length; j++)
            {
                if (IsWhole(shares[i] + shares[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsWhole(double share) => Math.Abs(share - 1) < SameShare;

    private static float ToFloat(bool value) => value ? 1 : 0;

    // a number and "square meters" in Georgian, Russian or Latin letters. A single Georgian letter for "m" counts only
    // when the word ends there
    [GeneratedRegex(
        @"([0-9]{1,4}(?:[.,][0-9]{1,2})?)\s*-?\s*(?:კვ|მ2|მ²|მ(?![\p{L}\p{N}_])|м2|м²|кв|m2|m²|sq)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizeRegex();
}
