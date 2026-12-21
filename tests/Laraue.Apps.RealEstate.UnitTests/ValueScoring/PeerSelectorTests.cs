using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ValueScoring;

public class PeerSelectorTests
{
    private static ComparedFlat Flat(
        long id,
        string? subdistrict = "Saburtalo",
        decimal? grade = 4,
        string? condition = null,
        string? district = "Vake")
    {
        return new ComparedFlat(id, district, subdistrict, condition, grade, 1_000);
    }

    private static ComparedFlat[] Flats(int count, long firstId = 100, string? subdistrict = "Saburtalo", decimal? grade = 4)
    {
        return Enumerable.Range(0, count).Select(i => Flat(firstId + i, subdistrict, grade)).ToArray();
    }

    [Fact]
    public void Find_ShouldUseTheSubdistrict_WhenItHasEnoughFlats()
    {
        var candidates = Flats(5).Concat(Flats(5, 200, "Vera")).ToArray();

        var peers = PeerSelector.Find(Flat(1), candidates);

        Assert.NotNull(peers);
        Assert.Equal("Saburtalo", peers.Area);
        Assert.Equal(5, peers.Flats.Count);
    }

    [Fact]
    public void Find_ShouldUseTheDistrict_WhenTheSubdistrictHasTooFewFlats()
    {
        var candidates = Flats(4).Concat(Flats(3, 200, "Vera")).ToArray();

        var peers = PeerSelector.Find(Flat(1), candidates);

        Assert.NotNull(peers);
        Assert.Equal("Vake", peers.Area);
        Assert.Equal(7, peers.Flats.Count);
    }

    [Fact]
    public void Find_ShouldBeNull_WhenTheDistrictHasTooFewFlats()
    {
        Assert.Null(PeerSelector.Find(Flat(1), Flats(4)));
    }

    [Fact]
    public void Find_ShouldNotCompareAFlatWithItself()
    {
        var candidates = Flats(5);

        Assert.Null(PeerSelector.Find(Flat(100), candidates));
    }

    [Fact]
    public void Find_ShouldSkipOtherDistricts()
    {
        var candidates = Enumerable.Range(0, 5)
            .Select(i => Flat(100 + i, district: "Old Tbilisi"))
            .ToArray();

        Assert.Null(PeerSelector.Find(Flat(1), candidates));
    }

    [Fact]
    public void Find_ShouldBeNull_WhenTheFlatHasNoDistrict()
    {
        Assert.Null(PeerSelector.Find(Flat(1, district: null), Flats(10)));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(3, true)]
    [InlineData(2.9, false)]
    [InlineData(5.1, false)]
    public void Find_ShouldTakeFlatsWithACloseGrade(double peerGrade, bool taken)
    {
        // the grade of the flat is 4, a grade closer than a step is the same finish
        var candidates = Flats(5, grade: (decimal)peerGrade);

        var peers = PeerSelector.Find(Flat(1, grade: 4), candidates);

        Assert.Equal(taken, peers is not null);
    }

    [Fact]
    public void Find_ShouldTakeFlatsDescribedTheSame_WhenTheFlatHasNoGrade()
    {
        var candidates = Enumerable.Range(0, 5)
            .Select(i => Flat(100 + i, grade: null, condition: "Black frame"))
            .Concat(Flats(5))
            .ToArray();

        var peers = PeerSelector.Find(Flat(1, grade: null, condition: "Black frame"), candidates);

        Assert.NotNull(peers);
        Assert.Equal(5, peers.Flats.Count);
        Assert.All(peers.Flats, x => Assert.Null(x.RenovationRating));
    }

    [Fact]
    public void Find_ShouldBeNull_WhenAFlatWithoutGradeHasNoCondition()
    {
        var candidates = Enumerable.Range(0, 5)
            .Select(i => Flat(100 + i, grade: null))
            .ToArray();

        Assert.Null(PeerSelector.Find(Flat(1, grade: null), candidates));
    }
}
