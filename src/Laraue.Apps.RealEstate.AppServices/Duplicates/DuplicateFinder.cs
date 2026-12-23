using System.Numerics;

namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <summary>
/// Finds the advertisements of one flat by <see cref="DuplicateRules"/> and chooses the main one of them.
/// </summary>
public static class DuplicateFinder
{
    /// <summary>
    /// The pairs of advertisements whose photos are worth comparing.
    /// </summary>
    public static IEnumerable<DuplicatePair> GetSimilarPairs(IEnumerable<DuplicateCandidate> candidates)
    {
        // an unknown floor says nothing about the flat
        foreach (var floor in candidates
            .Where(x => x.FloorNumber > 0)
            .GroupBy(x => new { x.FloorNumber, x.TotalFloorsNumber }))
        {
            var flats = floor.OrderBy(x => x.Square).ThenBy(x => x.Id).ToArray();
            for (var i = 0; i < flats.Length; i++)
            {
                for (var j = i + 1; j < flats.Length; j++)
                {
                    if (flats[i].Square < flats[j].Square * DuplicateRules.MinAreaRatio)
                    {
                        break;
                    }

                    yield return new DuplicatePair(flats[i], flats[j]);
                }
            }
        }
    }

    /// <summary>
    /// The main advertisement of every advertisement that is not the main one of its flat. An advertisement without
    /// duplicates and a main one are not in the result.
    /// </summary>
    public static IReadOnlyDictionary<long, long> FindMain(IReadOnlyCollection<DuplicateCandidate> candidates)
    {
        // each advertisement starts as a group of its own, a pair of duplicates joins two groups
        var parents = candidates.ToDictionary(x => x.Id, x => x.Id);
        foreach (var pair in GetSimilarPairs(candidates))
        {
            var first = GetRoot(parents, pair.First.Id);
            var second = GetRoot(parents, pair.Second.Id);
            if (first != second && HaveSamePhotos(pair.First, pair.Second))
            {
                parents[second] = first;
            }
        }

        var result = new Dictionary<long, long>();
        foreach (var group in candidates.GroupBy(x => GetRoot(parents, x.Id)))
        {
            var main = group
                .OrderBy(x => x.IsRisky)
                // the main one stands for the flat in the ranking, which needs a grade
                .ThenByDescending(x => x.IsGraded)
                .ThenBy(x => x.TotalPrice)
                .ThenByDescending(x => x.UpdatedAt)
                .ThenBy(x => x.Id)
                .First();

            foreach (var duplicate in group.Where(x => x.Id != main.Id))
            {
                result.Add(duplicate.Id, main.Id);
            }
        }

        return result;
    }

    private static bool HaveSamePhotos(DuplicateCandidate first, DuplicateCandidate second)
    {
        var required = first.Square == second.Square && first.TotalPrice == second.TotalPrice
            ? DuplicateRules.MinSamePhotosOfEqualOffers
            : DuplicateRules.MinSamePhotos;

        return CountSamePhotos(first.Fingerprints, second.Fingerprints) >= required;
    }

    /// <summary>
    /// Each photo is matched with one photo at most, so one picture repeated in an advertisement counts once.
    /// </summary>
    private static int CountSamePhotos(IReadOnlyList<long> first, IReadOnlyList<long> second)
    {
        // runs for every similar pair, so it creates no objects
        Span<bool> used = stackalloc bool[second.Count];
        var count = 0;
        for (var i = 0; i < first.Count; i++)
        {
            var closest = -1;
            var closestDistance = DuplicateRules.MaxPhotoDistance + 1;
            for (var j = 0; j < second.Count; j++)
            {
                var distance = BitOperations.PopCount((ulong)(first[i] ^ second[j]));
                if (!used[j] && distance < closestDistance)
                {
                    closest = j;
                    closestDistance = distance;
                }
            }

            if (closest >= 0)
            {
                used[closest] = true;
                count++;
            }
        }

        return count;
    }

    private static long GetRoot(Dictionary<long, long> parents, long id)
    {
        while (parents[id] != id)
        {
            id = parents[id] = parents[parents[id]];
        }

        return id;
    }
}

public sealed record DuplicatePair(DuplicateCandidate First, DuplicateCandidate Second);
