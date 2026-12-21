using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ValueScoring;

public class ValueRankingTests
{
    private static ScoredFlat[] Flats(
        int count, string district = "Vake", string? subdistrict = "Saburtalo", long firstId = 1, decimal firstScore = 0.1m)
    {
        return Enumerable.Range(0, count)
            .Select(i => new ScoredFlat(firstId + i, district, subdistrict, firstScore + i / 10m))
            .ToArray();
    }

    [Fact]
    public void Rank_ShouldGiveTheBestFlatTheHighestPercentile()
    {
        var positions = ValueRanking.Rank(Flats(5));

        // 1 is the worst, 5 is the best: 4 of 5 flats score lower
        Assert.Equal(0m, positions[1].Percentile);
        Assert.Equal(0.8m, positions[5].Percentile);
        Assert.Equal(5, positions[5].PoolSize);
        Assert.Equal("Saburtalo", positions[5].Area);
    }

    [Fact]
    public void Rank_ShouldGiveEqualFlatsTheSamePercentile()
    {
        var flats = Flats(5).Select(x => x with { Score = 0.5m }).ToArray();

        var positions = ValueRanking.Rank(flats);

        Assert.All(positions.Values, x => Assert.Equal(0m, x.Percentile));
    }

    [Fact]
    public void Rank_ShouldRankInTheDistrict_WhenTheSubdistrictHasTooFewFlats()
    {
        var flats = Flats(4).Concat(Flats(3, subdistrict: "Vera", firstId: 10)).ToArray();

        var positions = ValueRanking.Rank(flats);

        Assert.Equal(7, positions.Count);
        Assert.All(positions.Values, x => Assert.Equal("Vake", x.Area));
        Assert.All(positions.Values, x => Assert.Equal(7, x.PoolSize));
    }

    [Fact]
    public void Rank_ShouldNotRankTheFlatsOfAnotherSubdistrictTogether()
    {
        var flats = Flats(5).Concat(Flats(5, subdistrict: "Vera", firstId: 10, firstScore: 0.6m)).ToArray();

        var positions = ValueRanking.Rank(flats);

        Assert.Equal("Saburtalo", positions[1].Area);
        Assert.Equal("Vera", positions[10].Area);
        // the best flat of Saburtalo scores lower than the worst of Vera, and is still the best in its pool
        Assert.Equal(0.8m, positions[5].Percentile);
        Assert.Equal(0m, positions[10].Percentile);
    }

    [Fact]
    public void Rank_ShouldGiveNoPosition_WhenTheDistrictHasTooFewFlats()
    {
        Assert.Empty(ValueRanking.Rank(Flats(4)));
    }

    [Fact]
    public void Rank_ShouldRankFlatsWithoutSubdistrictInTheDistrict()
    {
        var positions = ValueRanking.Rank(Flats(5, subdistrict: null));

        Assert.All(positions.Values, x => Assert.Equal("Vake", x.Area));
    }

    [Fact]
    public void Rank_ShouldNotRankFlatsOfDifferentDistrictsTogether()
    {
        var flats = Flats(3).Concat(Flats(3, district: "Old Tbilisi", firstId: 10)).ToArray();

        Assert.Empty(ValueRanking.Rank(flats));
    }
}
