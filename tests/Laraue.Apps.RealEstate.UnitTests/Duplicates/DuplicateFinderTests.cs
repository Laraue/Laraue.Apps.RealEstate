using Laraue.Apps.RealEstate.AppServices.Duplicates;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Duplicates;

public class DuplicateFinderTests
{
    // far from each other: any two differ by 32 bits
    private const long A = 0x00000000FFFFFFFF;
    private const long B = 0x0000FFFF0000FFFF;
    private const long C = 0x00FF00FF00FF00FF;
    private const long D = 0x0F0F0F0F0F0F0F0F;

    private static readonly DateTime Now = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

    private static DuplicateCandidate Flat(long id, params long[] photos)
    {
        return new DuplicateCandidate(id, 3, 9, 60, 100_000, IsRisky: false, IsGraded: true, Now)
        {
            Fingerprints = photos,
        };
    }

    private static Dictionary<long, long> Find(params DuplicateCandidate[] flats)
    {
        return DuplicateFinder.FindMain(flats).ToDictionary();
    }

    [Fact]
    public void FindMain_SamePhotosAndCloseParameters_IsOneFlat()
    {
        var result = Find(Flat(1, A, B, C), Flat(2, C, A, B) with { Square = 57, TotalPrice = 150_000 });

        Assert.Equal(new Dictionary<long, long> { [2] = 1 }, result);
    }

    [Fact]
    public void FindMain_PhotosDifferByFewBits_AreTheSame()
    {
        Assert.Single(Find(Flat(1, A, B, C), Flat(2, A ^ 0b111111, B, C)));
        Assert.Empty(Find(Flat(1, A, B, C) with { Square = 59 }, Flat(2, A ^ 0b1111111, B, C)));
    }

    [Fact]
    public void FindMain_TwoSamePhotos_AreEnoughOnlyForEqualAreaAndPrice()
    {
        Assert.Single(Find(Flat(1, A, B), Flat(2, A, B)));
        Assert.Empty(Find(Flat(1, A, B), Flat(2, A, B) with { TotalPrice = 101_000 }));
        Assert.Empty(Find(Flat(1, A, B), Flat(2, A, B) with { Square = 61 }));
        Assert.Empty(Find(Flat(1, A), Flat(2, A)));
    }

    [Fact]
    public void FindMain_OnePictureRepeated_CountsOnce()
    {
        Assert.Empty(Find(Flat(1, A, A, A), Flat(2, A, B, C)));
    }

    [Fact]
    public void FindMain_AnotherFloorBuildingOrArea_IsAnotherFlat()
    {
        var flat = Flat(1, A, B, C);

        Assert.Empty(Find(flat, flat with { Id = 2, FloorNumber = 4 }));
        Assert.Empty(Find(flat, flat with { Id = 2, TotalFloorsNumber = 10 }));
        Assert.Empty(Find(flat, flat with { Id = 2, Square = 56 }));
    }

    [Fact]
    public void FindMain_UnknownFloor_IsNotCompared()
    {
        var flat = Flat(1, A, B, C) with { FloorNumber = 0 };

        Assert.Empty(Find(flat, flat with { Id = 2 }));
    }

    [Fact]
    public void FindMain_AdvertisementsJoinedByAThirdOne_HaveOneMain()
    {
        // 1 and 3 have one photo in common, 2 has three with each of them
        var result = Find(
            Flat(1, A, B, C),
            Flat(2, A, B, C, D, ~A) with { TotalPrice = 90_000 },
            Flat(3, C, D, ~A) with { TotalPrice = 95_000 });

        Assert.Equal(new Dictionary<long, long> { [1] = 2, [3] = 2 }, result);
    }

    [Fact]
    public void FindMain_ChoosesWithoutRiskThenGradedThenCheapestThenNewest()
    {
        var risky = Flat(1, A, B, C) with { TotalPrice = 80_000, IsRisky = true };
        var ungraded = Flat(2, A, B, C) with { TotalPrice = 85_000, IsGraded = false };
        var expensive = Flat(3, A, B, C) with { TotalPrice = 95_000 };
        var old = Flat(4, A, B, C) with { TotalPrice = 90_000, UpdatedAt = Now.AddDays(-1) };
        var best = Flat(5, A, B, C) with { TotalPrice = 90_000 };

        var result = Find(risky, ungraded, expensive, old, best);

        Assert.Equal(4, result.Count);
        Assert.All(result.Values, main => Assert.Equal(5, main));
        Assert.Equal(4, Find(risky, ungraded, expensive, old)[3]);
        Assert.Equal(3, Find(risky, ungraded, expensive)[2]);
        Assert.Equal(2, Find(risky, ungraded)[1]);
    }
}
