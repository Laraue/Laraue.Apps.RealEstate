namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// A flat with its score.
/// </summary>
public sealed record ScoredFlat(long Id, string District, string? Subdistrict, decimal Score);

/// <summary>
/// Where a flat stands among the scored flats of its area.
/// </summary>
/// <param name="Percentile">The share of the flats in the area, this one included, with a lower score.</param>
/// <param name="PoolSize">The number of scored flats in the area.</param>
/// <param name="Area">The subdistrict, or the district when the subdistrict has too few scored flats.</param>
public sealed record ValuePosition(decimal Percentile, int PoolSize, string Area);

public static class ValueRanking
{
    private const int Digits = 4;

    /// <summary>
    /// Ranks each flat among the scored flats of its subdistrict, or of its district when the subdistrict has too few
    /// of them. A flat in an area with too few scored flats gets no position.
    /// </summary>
    public static IReadOnlyDictionary<long, ValuePosition> Rank(IReadOnlyCollection<ScoredFlat> flats)
    {
        var byDistrict = flats.ToLookup(x => x.District);
        var bySubdistrict = flats
            .Where(x => x.Subdistrict is not null)
            .ToLookup(x => (x.District, x.Subdistrict));

        var positions = new Dictionary<long, ValuePosition>();

        foreach (var flat in flats)
        {
            var area = flat.Subdistrict;
            ScoredFlat[] pool = [];

            if (area is not null)
            {
                pool = bySubdistrict[(flat.District, flat.Subdistrict)].ToArray();
            }

            if (pool.Length < PeerSelector.MinPeers)
            {
                area = flat.District;
                pool = byDistrict[flat.District].ToArray();
            }

            if (area is null || pool.Length < PeerSelector.MinPeers)
            {
                continue;
            }

            var lower = pool.Count(x => x.Score < flat.Score);
            positions[flat.Id] = new ValuePosition(
                Math.Round((decimal)lower / pool.Length, Digits),
                pool.Length,
                area);
        }

        return positions;
    }
}
