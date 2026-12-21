namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// Picks the flats to compare a flat with: those of the same area and finish. Used by the price line of a flat and by
/// its value score, so the two always agree.
/// </summary>
public static class PeerSelector
{
    /// <summary>
    /// The fewest flats a comparison is made with. Fewer flats say nothing about the market.
    /// </summary>
    public const int MinPeers = 5;

    private const decimal ComparedGradeDistance = 1;

    /// <summary>
    /// Compares a flat with the flats of the same district and finish: those with a close grade, or, for a flat
    /// without a grade, those the seller describes the same way. The subdistrict is used when it has enough such
    /// flats, otherwise the district. Null when there are too few flats to compare with.
    /// </summary>
    public static FlatPeers? Find(ComparedFlat flat, IEnumerable<ComparedFlat> candidates)
    {
        if (flat.District is null)
        {
            return null;
        }

        var similar = candidates
            .Where(x => x.Id != flat.Id && x.District == flat.District)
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
