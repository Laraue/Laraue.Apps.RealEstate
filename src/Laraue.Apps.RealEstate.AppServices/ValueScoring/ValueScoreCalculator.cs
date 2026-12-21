namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// How good a flat is for its price: half its renovation grade, half how far its price is below the price of similar
/// flats. The numbers live here so they are changed in one place.
/// </summary>
public static class ValueScoreCalculator
{
    /// <summary>The best renovation grade, a flat finished by a design project.</summary>
    public const decimal MaxGrade = 6;

    /// <summary>
    /// A price this far below the price of similar flats, as a share of it, gets the full price part,
    /// a price this far above gets none.
    /// </summary>
    public const decimal PriceRange = 0.30m;

    /// <summary>
    /// A price this far below the price of similar flats, as a share of it, is more likely a mistake in the listing
    /// (a wrong price or area) than a bargain, so such a flat gets no score.
    /// </summary>
    public const decimal SuspiciousDiscount = 0.50m;

    private const decimal GradeWeight = 0.5m;
    private const int Digits = 4;

    /// <summary>
    /// The score from 0 to 1. Null when similar flats have no price to compare with, and when the price is
    /// <see cref="SuspiciousDiscount"/> or more below theirs.
    /// </summary>
    public static decimal? Score(decimal grade, decimal squareMeterPrice, decimal similarSquareMeterPrice)
    {
        if (similarSquareMeterPrice <= 0)
        {
            return null;
        }

        // 0.2 is a price 20% below the price of similar flats, -0.2 a price 20% above it
        var discount = 1 - squareMeterPrice / similarSquareMeterPrice;
        if (discount >= SuspiciousDiscount)
        {
            return null;
        }

        var gradePart = Math.Clamp(grade / MaxGrade, 0, 1);
        var pricePart = Math.Clamp((discount + PriceRange) / (2 * PriceRange), 0, 1);

        return Math.Round(GradeWeight * gradePart + (1 - GradeWeight) * pricePart, Digits);
    }
}
