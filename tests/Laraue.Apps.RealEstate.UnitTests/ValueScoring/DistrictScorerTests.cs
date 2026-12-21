using Laraue.Apps.RealEstate.AppServices.Extensions;
using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ValueScoring;

public class DistrictScorerTests
{
    private static DistrictFlat[] RandomFlats(Random random, int count)
    {
        // few distinct grades and prices make many ties, which is where a window or a median goes wrong
        string?[] subdistricts = ["Saburtalo", "Vera", "Vake", null];

        return Enumerable.Range(0, count)
            .Select(i => new DistrictFlat(
                i,
                subdistricts[random.Next(subdistricts.Length)],
                random.Next(2, 13) / 2m,
                random.Next(20, 40) * 50m,
                // sizes from 30 to 300 square meters, so a flat has peers in a window and not peers outside of it
                random.Next(3, 31) * 10m))
            .ToArray();
    }

    /// <summary>
    /// The score as it is found by comparing each flat with all others, one by one.
    /// </summary>
    private static Dictionary<long, decimal> Reference(DistrictFlat[] candidates, DistrictFlat[] subjects)
    {
        var compared = candidates
            .Select(x => new ComparedFlat(
                x.Id, "Vake", x.Subdistrict, null, x.RenovationRating, x.SquareMeterPrice, x.Square))
            .ToArray();

        var scores = new Dictionary<long, decimal>();
        foreach (var subject in subjects)
        {
            var flat = new ComparedFlat(
                subject.Id,
                "Vake",
                subject.Subdistrict,
                null,
                subject.RenovationRating,
                subject.SquareMeterPrice,
                subject.Square);

            if (PeerSelector.Find(flat, compared) is { } peers
                && ValueScoreCalculator.Score(
                    subject.RenovationRating,
                    subject.SquareMeterPrice,
                    peers.Flats.Select(x => x.SquareMeterPrice).Median()) is { } score)
            {
                scores[subject.Id] = score;
            }
        }

        return scores;
    }

    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 25)]
    [InlineData(3, 60)]
    [InlineData(4, 300)]
    [InlineData(5, 300)]
    [InlineData(6, 1_000)]
    public void Score_ShouldGiveTheScoresOfTheFlatByFlatComparison(int seed, int count)
    {
        var random = new Random(seed);
        var candidates = RandomFlats(random, count);
        // not every flat is scored, the others are only compared with
        var subjects = candidates.Where(_ => random.Next(3) != 0).ToArray();

        var scores = DistrictScorer.Score(candidates, subjects);

        Assert.Equal(Reference(candidates, subjects), scores);
    }

    [Fact]
    public void Score_ShouldSkipASubject_WhenItIsNotAmongTheCandidates()
    {
        var candidates = RandomFlats(new Random(7), 50);
        var stranger = new DistrictFlat(9_999, "Vera", 4, 1_000, 60);

        var scores = DistrictScorer.Score(candidates, [stranger]);

        Assert.Empty(scores);
    }

    [Fact]
    public void Score_ShouldBeEmpty_WhenThereAreNoFlats()
    {
        Assert.Empty(DistrictScorer.Score([], []));
    }
}
