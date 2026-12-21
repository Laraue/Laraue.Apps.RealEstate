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
        string? district = "Vake",
        decimal square = 60)
    {
        return new ComparedFlat(id, district, subdistrict, condition, grade, 1_000, square);
    }

    private static ComparedFlat[] Flats(
        int count, long firstId = 100, string? subdistrict = "Saburtalo", decimal? grade = 4, decimal square = 60)
    {
        return Enumerable.Range(0, count).Select(i => Flat(firstId + i, subdistrict, grade, square: square)).ToArray();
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

    [Theory]
    // the area of the flat is 100, the flats of a similar size are those of 71.43 to 140 square meters
    [InlineData(140, true)]
    [InlineData(141, false)]
    [InlineData(72, true)]
    [InlineData(71, false)]
    [InlineData(100, true)]
    [InlineData(300, false)]
    public void Find_ShouldTakeFlatsOfASimilarSize(double peerSquare, bool taken)
    {
        var candidates = Flats(5, square: (decimal)peerSquare);

        var peers = PeerSelector.Find(Flat(1, square: 100), candidates);

        Assert.Equal(taken, peers is not null);
    }

    [Theory]
    [InlineData(100, 140)]
    [InlineData(100, 141)]
    [InlineData(71, 100)]
    [InlineData(72, 100)]
    [InlineData(50, 200)]
    [InlineData(300, 214)]
    public void IsSimilarSize_ShouldGiveTheSameAnswer_WhenTheFlatsAreSwapped(double square, double other)
    {
        Assert.Equal(
            PeerSelector.IsSimilarSize((decimal)square, (decimal)other),
            PeerSelector.IsSimilarSize((decimal)other, (decimal)square));
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(60, 0)]
    public void IsSimilarSize_ShouldBeFalse_WhenAFlatHasNoArea(double square, double other)
    {
        Assert.False(PeerSelector.IsSimilarSize((decimal)square, (decimal)other));
    }

    [Fact]
    public void Find_ShouldTakeOnlyFlatsInTheWindowOfTheFlat_WhenFlatsOfManySizesAreThere()
    {
        // the window of 130 square meters is 92.9 to 182: the 90 and the smaller flats are outside of it
        var candidates = new[] { 60m, 80m, 90m, 100m, 100m, 110m, 110m, 130m, 130m }
            .Select((square, i) => Flat(100 + i, square: square))
            .ToArray();

        var peers = PeerSelector.Find(Flat(1, square: 130), candidates);

        Assert.NotNull(peers);
        Assert.Equal(new[] { 100m, 100m, 110m, 110m, 130m, 130m }, peers.Flats.Select(x => x.Square).Order());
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
