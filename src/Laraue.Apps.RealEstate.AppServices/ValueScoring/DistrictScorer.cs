namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// A graded flat of one district that other flats are compared with, or that is scored.
/// </summary>
public sealed record DistrictFlat(long Id, string? Subdistrict, decimal RenovationRating, decimal SquareMeterPrice);

/// <summary>
/// Scores the graded flats of one district. The result is the same as comparing each flat with the flats found by
/// <see cref="PeerSelector"/> one by one, which reads all flats for each flat and so takes time in proportion to the
/// square of their number. Here the flats of an area are sorted by grade, the flats with a close grade are a window that
/// slides over them as the grade grows, and the median price of the window comes from a tree of price ranks: a flat costs
/// about the logarithm of the number of flats.
/// </summary>
public static class DistrictScorer
{
    /// <summary>
    /// The score of each flat of <paramref name="subjects"/> that has enough similar flats, by its id.
    /// </summary>
    /// <param name="candidates">The flats to compare with: all graded flats of the district that are compared.</param>
    /// <param name="subjects">The flats to score. Each is one of <paramref name="candidates"/>, others are skipped.</param>
    public static IReadOnlyDictionary<long, decimal> Score(
        IReadOnlyCollection<DistrictFlat> candidates,
        IReadOnlyCollection<DistrictFlat> subjects)
    {
        var inDistrict = PeerPrices(candidates, subjects);

        var inSubdistrict = new Dictionary<long, Peers>();
        var subjectsBySubdistrict = subjects
            .Where(x => x.Subdistrict is not null)
            .GroupBy(x => x.Subdistrict!)
            .ToDictionary(x => x.Key, x => x.ToArray());

        foreach (var (subdistrict, group) in subjectsBySubdistrict)
        {
            var area = candidates.Where(x => x.Subdistrict == subdistrict).ToArray();
            foreach (var (id, peers) in PeerPrices(area, group))
            {
                inSubdistrict[id] = peers;
            }
        }

        var scores = new Dictionary<long, decimal>();
        foreach (var subject in subjects)
        {
            // the subdistrict is used when it has enough flats, otherwise the district
            var peers = inSubdistrict.TryGetValue(subject.Id, out var sub) && sub.Count >= PeerSelector.MinPeers
                ? sub
                : inDistrict.GetValueOrDefault(subject.Id);

            if (peers.Count < PeerSelector.MinPeers)
            {
                continue;
            }

            if (ValueScoreCalculator.Score(subject.RenovationRating, subject.SquareMeterPrice, peers.MedianPrice) is { } score)
            {
                scores[subject.Id] = score;
            }
        }

        return scores;
    }

    /// <summary>
    /// For each subject, the number of other flats with a grade at most one step away, and their median price.
    /// </summary>
    private static Dictionary<long, Peers> PeerPrices(
        IReadOnlyCollection<DistrictFlat> candidates,
        IReadOnlyCollection<DistrictFlat> subjects)
    {
        var result = new Dictionary<long, Peers>();
        if (candidates.Count == 0 || subjects.Count == 0)
        {
            return result;
        }

        var flats = candidates.OrderBy(x => x.RenovationRating).ToArray();
        var indexById = new Dictionary<long, int>(flats.Length);
        for (var i = 0; i < flats.Length; i++)
        {
            indexById[flats[i].Id] = i;
        }

        // a flat gets the rank of its price, ties are broken by the order of the flats: ranks are all different
        var byPrice = Enumerable.Range(0, flats.Length).OrderBy(i => flats[i].SquareMeterPrice).ToArray();
        var rankOf = new int[flats.Length];
        var priceOfRank = new decimal[flats.Length];
        for (var rank = 0; rank < byPrice.Length; rank++)
        {
            rankOf[byPrice[rank]] = rank;
            priceOfRank[rank] = flats[byPrice[rank]].SquareMeterPrice;
        }

        var tree = new RankTree(flats.Length);

        // flats [low, high) are the window, it only moves forward because the subjects are taken by growing grade
        int low = 0, high = 0;
        foreach (var subject in subjects.OrderBy(x => x.RenovationRating))
        {
            if (!indexById.TryGetValue(subject.Id, out var self))
            {
                continue;
            }

            while (high < flats.Length && flats[high].RenovationRating <= subject.RenovationRating + 1)
            {
                tree.Add(rankOf[high++], 1);
            }

            while (low < high && flats[low].RenovationRating < subject.RenovationRating - 1)
            {
                tree.Add(rankOf[low++], -1);
            }

            // the subject is in its own window, a flat is not compared with itself
            tree.Add(rankOf[self], -1);
            var count = high - low - 1;
            if (count > 0)
            {
                var middle = count / 2;
                var median = count % 2 == 1
                    ? priceOfRank[tree.Find(middle)]
                    : (priceOfRank[tree.Find(middle - 1)] + priceOfRank[tree.Find(middle)]) / 2;
                result[subject.Id] = new Peers(count, median);
            }

            tree.Add(rankOf[self], 1);
        }

        return result;
    }

    private readonly record struct Peers(int Count, decimal MedianPrice);

    /// <summary>
    /// How many flats of the window have each price rank, with the search of the flat that has the given place in the
    /// order of prices.
    /// </summary>
    private sealed class RankTree(int size)
    {
        private readonly int[] _tree = new int[size + 1];

        public void Add(int rank, int delta)
        {
            for (var i = rank + 1; i <= size; i += i & -i)
            {
                _tree[i] += delta;
            }
        }

        /// <summary>
        /// The rank of the flat that is at the zero-based <paramref name="place"/> among the flats in the window.
        /// </summary>
        public int Find(int place)
        {
            var position = 0;
            var left = place + 1;
            for (var step = System.Numerics.BitOperations.RoundUpToPowerOf2((uint)size + 1) >> 1; step > 0; step >>= 1)
            {
                var next = position + (int)step;
                if (next <= size && _tree[next] < left)
                {
                    position = next;
                    left -= _tree[next];
                }
            }

            return position;
        }
    }
}
