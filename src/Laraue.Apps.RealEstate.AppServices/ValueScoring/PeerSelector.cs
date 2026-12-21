namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// Picks the flats to compare a flat with: those of the same area, finish and size. Used by the price line of a flat and by
/// its value score, so the two always agree.
/// </summary>
public static class PeerSelector
{
    /// <summary>
    /// The fewest flats a comparison is made with. Fewer flats say nothing about the market.
    /// </summary>
    public const int MinPeers = 5;

    /// <summary>
    /// Flats are similar in size when the larger area is at most this many times the smaller one: a flat of 100 m²
    /// is compared with flats of 71 to 140 m². Big flats cost less per square meter and small ones more, so a flat is
    /// not compared with flats of a very different size.
    /// </summary>
    public const decimal MaxAreaRatio = 1.4m;

    private const decimal ComparedGradeDistance = 1;

    /// <summary>
    /// Whether two flats are close in size, see <see cref="MaxAreaRatio"/>. The answer is the same in both directions.
    /// </summary>
    public static bool IsSimilarSize(decimal square, decimal otherSquare)
    {
        return square > 0
            && otherSquare > 0
            && square <= otherSquare * MaxAreaRatio
            && otherSquare <= square * MaxAreaRatio;
    }

    /// <summary>
    /// Compares a flat with the flats of the same district, finish and size: those with a close grade, or, for a flat
    /// without a grade, those the seller describes the same way, and with a close area. The subdistrict is used when
    /// it has enough such flats, otherwise the district. Null when there are too few flats to compare with.
    /// </summary>
    public static FlatPeers? Find(ComparedFlat flat, IEnumerable<ComparedFlat> candidates)
    {
        if (flat.District is null)
        {
            return null;
        }

        var similar = candidates
            .Where(x => x.Id != flat.Id && x.District == flat.District && IsSimilarSize(flat.Square, x.Square))
            .Where(x => HasSameFinish(flat, x))
            .ToArray();

        if (flat.Subdistrict is not null)
        {
            var peers = similar.Where(x => x.Subdistrict == flat.Subdistrict).ToArray();
            if (peers.Length >= MinPeers)
            {
                return new FlatPeers(flat.Subdistrict, peers);
            }
        }

        return similar.Length >= MinPeers ? new FlatPeers(flat.District, similar) : null;
    }

    private static bool HasSameFinish(ComparedFlat flat, ComparedFlat other)
    {
        return flat.RenovationRating is { } grade
            ? other.RenovationRating is { } otherGrade && Math.Abs(grade - otherGrade) <= ComparedGradeDistance
            : other.RenovationRating is null
                && flat.Condition is not null
                && other.Condition == flat.Condition;
    }
}
