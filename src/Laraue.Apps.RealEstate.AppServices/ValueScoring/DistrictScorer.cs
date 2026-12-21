namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// A graded flat of one district that other flats are compared with, or that is scored.
/// </summary>
public sealed record DistrictFlat(
    long Id,
    string? Subdistrict,
    decimal RenovationRating,
    decimal SquareMeterPrice,
    decimal Square);

/// <summary>
/// Scores the graded flats of one district. The result is the same as comparing each flat with the flats found by
/// <see cref="PeerSelector"/> one by one, which reads all flats for each flat and so takes time in proportion to the
/// square of their number. Here the flats of an area are sorted by their area in square meters, so the flats of a similar
/// size are one range of the list found by a binary search. The flats of that range with a close grade are the peers
/// and the median of their prices comes from a selection that does not sort them. A flat costs as much as the number of
/// flats of a similar size, not of the whole district.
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

        // the subdistrict is used when it has enough flats, otherwise the district: only these flats need the district
        var needDistrict = subjects
            .Where(x => !inSubdistrict.TryGetValue(x.Id, out var sub) || sub.Count < PeerSelector.MinPeers)
            .ToArray();
        var inDistrict = PeerPrices(candidates, needDistrict);

        var scores = new Dictionary<long, decimal>();
        foreach (var subject in subjects)
        {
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
    /// For each subject, the number of other flats of a similar size and with a grade at most one step away, and their
    /// median price.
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

        var flats = candidates.Where(x => x.Square > 0).OrderBy(x => x.Square).ToArray();
        var squares = flats.Select(x => x.Square).ToArray();
        var known = candidates.Select(x => x.Id).ToHashSet();
        var prices = new decimal[flats.Length];

        foreach (var subject in subjects)
        {
            if (subject.Square <= 0 || !known.Contains(subject.Id))
            {
                continue;
            }

            // the flats between these two are the flats of a similar size, the same rule as PeerSelector.IsSimilarSize
            var low = FirstIndex(squares, x => x * PeerSelector.MaxAreaRatio >= subject.Square);
            var high = FirstIndex(squares, x => x > subject.Square * PeerSelector.MaxAreaRatio);

            var count = 0;
            for (var i = low; i < high; i++)
            {
                var flat = flats[i];
                if (flat.Id != subject.Id && Math.Abs(flat.RenovationRating - subject.RenovationRating) <= 1)
                {
                    prices[count++] = flat.SquareMeterPrice;
                }
            }

            if (count > 0)
            {
                result[subject.Id] = new Peers(count, Median(prices.AsSpan(0, count)));
            }
        }

        return result;
    }

    /// <summary>
    /// The index of the first value that satisfies <paramref name="condition"/>, when the values do not satisfy it up to
    /// some index and do from there on. The length when none does.
    /// </summary>
    private static int FirstIndex(decimal[] values, Func<decimal, bool> condition)
    {
        int low = 0, high = values.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (condition(values[middle]))
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return low;
    }

    /// <summary>
    /// The median of the values, which are left partly ordered. As the median of an even number of values is the mean
    /// of the two in the middle, the same as <c>MedianExtensions.Median</c>.
    /// </summary>
    private static decimal Median(Span<decimal> values)
    {
        var middle = values.Length / 2;
        Select(values, middle);
        var upper = values[middle];
        if (values.Length % 2 == 1)
        {
            return upper;
        }

        // after the selection the values before the middle are not greater than it, the lower one is the largest of them
        var lower = values[0];
        for (var i = 1; i < middle; i++)
        {
            lower = Math.Max(lower, values[i]);
        }

        return (lower + upper) / 2;
    }

    /// <summary>
    /// Puts the value that would be at <paramref name="place"/> in the sorted order there, with no greater values before
    /// it and no smaller after (quickselect). Takes time in proportion to the number of values.
    /// </summary>
    private static void Select(Span<decimal> values, int place)
    {
        int low = 0, high = values.Length - 1;
        while (low < high)
        {
            var pivot = values[low + (high - low) / 2];
            int i = low, j = high;
            while (i <= j)
            {
                while (values[i] < pivot)
                {
                    i++;
                }

                while (values[j] > pivot)
                {
                    j--;
                }

                if (i <= j)
                {
                    (values[i], values[j]) = (values[j], values[i]);
                    i++;
                    j--;
                }
            }

            if (place <= j)
            {
                high = j;
            }
            else if (place >= i)
            {
                low = i;
            }
            else
            {
                return;
            }
        }
    }

    private readonly record struct Peers(int Count, decimal MedianPrice);
}
