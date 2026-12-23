using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.ValueScoring;

[IntegrationTest]
public sealed class ValueScoreServiceTests : TestWithDatabase
{
    private static readonly DateTime Now = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private readonly ValueScoreService _service;

    public ValueScoreServiceTests()
    {
        _service = new ValueScoreService(DbContext);

        // six flats of one subdistrict, the first is the cheapest, each is compared with the other five
        for (var i = 0; i < 6; i++)
        {
            DbContext.Advertisements.Add(Flat($"flat-{i}", 100_000 + i * 10_000));
        }

        DbContext.SaveChanges();
    }

    private static Advertisement Flat(
        string sourceId, decimal price, string district = "Vake", string subdistrict = "Saburtalo")
    {
        return new Advertisement
        {
            SourceId = sourceId,
            CityId = 1,
            District = district,
            Subdistrict = subdistrict,
            Square = 50,
            TotalPrice = price,
            RoomsCount = 2,
            FloorNumber = 2,
            TotalFloorsNumber = 9,
            RenovationRating = 5,
            UpdatedAt = Now,
            ReadyAt = Now,
            TextAnalyzedAt = Now,
        };
    }

    private async Task<Advertisement> GetAsync(string sourceId)
    {
        return await DbContext.Advertisements
            .AsNoTracking()
            .SingleAsync(x => x.SourceId == sourceId);
    }

    [Fact]
    public async Task Recalculate_ShouldScoreFlats_WhenTheyCanBeRankedAsync()
    {
        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
        Assert.Equal(6, result.Updated);

        var cheapest = await GetAsync("flat-0");
        var dearest = await GetAsync("flat-5");
        Assert.True(cheapest.ValueScore > dearest.ValueScore);
        Assert.Equal("Saburtalo", cheapest.ValueArea);
        Assert.Equal(6, cheapest.ValuePoolSize);
        // five of six flats score lower than the cheapest
        Assert.Equal(0.8333m, cheapest.ValuePercentile);
        Assert.Equal(0m, dearest.ValuePercentile);
    }

    [Fact]
    public async Task Recalculate_ShouldSaveNothing_WhenNothingChangedAsync()
    {
        await _service.RecalculateAsync();

        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
        Assert.Equal(0, result.Updated);
    }

    [Theory]
    [InlineData(DescriptionTags.NotBuiltYet)]
    [InlineData(DescriptionTags.InstallmentPlan)]
    [InlineData(DescriptionTags.ExtrasPricedSeparately)]
    [InlineData(DescriptionTags.RentedOut)]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenItHasARiskyTagAsync(DescriptionTags tag)
    {
        // a seventh flat keeps five similar ones for each flat that is left, a flat with a tenant is not compared with
        DbContext.Advertisements.Add(Flat("flat-6", 160_000));
        await DbContext.SaveChangesAsync();
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextTags, tag));

        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldScoreAFlat_WhenItHasAHarmlessTagAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextTags, DescriptionTags.OwnerDirect));

        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
    }

    [Fact]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenItsPriceIsSuspiciouslyLowAsync()
    {
        // far more than half below the five others
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TotalPrice, 40_000m).SetProperty(y => y.SquareMeterPrice, 800m));

        var result = await _service.RecalculateAsync();

        Assert.Equal(5, result.Scored);
        Assert.Null((await GetAsync("flat-0")).ValueScore);
        Assert.NotNull((await GetAsync("flat-1")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldCompareFlatsOfASimilarSizeOnly_WhenTheSubdistrictHasFlatsOfManySizesAsync()
    {
        // six flats of 50 square meters are there, a flat of 200 is no peer of theirs and has none of its own size
        var big = Flat("big", 100_000);
        big.Square = 200;
        DbContext.Advertisements.Add(big);
        await DbContext.SaveChangesAsync();

        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
        Assert.Null((await GetAsync("big")).ValueScore);
        // the six flats are compared with one another, the big flat is not in their pool
        Assert.Equal(6, (await GetAsync("flat-0")).ValuePoolSize);
    }

    [Fact]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenItsDescriptionWasNotReadAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextAnalyzedAt, (DateTime?)null));

        await _service.RecalculateAsync();

        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenItHasNoGradeAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.RenovationRating, (decimal?)null));

        await _service.RecalculateAsync();

        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldNotScoreFlats_WhenTheyHaveTooFewSimilarFlatsAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0" || x.SourceId == "flat-1")
            .ExecuteDeleteAsync();

        // four flats are left, each has three similar ones
        var result = await _service.RecalculateAsync();

        Assert.Equal(0, result.Scored);
    }

    [Theory]
    [InlineData(DescriptionTags.RentedOut)]
    [InlineData(DescriptionTags.NotAFlat)]
    [InlineData(DescriptionTags.AreaNotAllLiving)]
    [InlineData(DescriptionTags.DeveloperListing)]
    public async Task Recalculate_ShouldTakeAwayTheScore_WhenTheFlatStopsBeingRankedAsync(DescriptionTags tag)
    {
        await _service.RecalculateAsync();
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextTags, tag));

        await _service.RecalculateAsync();

        var flat = await GetAsync("flat-0");
        Assert.Null(flat.ValueScore);
        Assert.Null(flat.ValuePercentile);
        Assert.Null(flat.ValuePoolSize);
        Assert.Null(flat.ValueArea);
    }

    [Fact]
    public async Task Recalculate_ShouldTakeAwayTheScore_WhenTheFlatIsDeletedAsync()
    {
        await _service.RecalculateAsync();
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DeletedAt, Now));

        await _service.RecalculateAsync();

        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenItIsNotReadyAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.ReadyAt, (DateTime?)null));

        await _service.RecalculateAsync();

        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Theory]
    [InlineData(DescriptionTags.RentedOut)]
    [InlineData(DescriptionTags.NotAFlat)]
    [InlineData(DescriptionTags.AreaNotAllLiving)]
    [InlineData(DescriptionTags.DeveloperListing)]
    public async Task Recalculate_ShouldNotCompareWithAFlat_WhenItsPriceIsNotComparableAsync(DescriptionTags tag)
    {
        // a seventh, cheap flat of this kind must not pull the price of similar flats down
        var other = Flat("other", 20_000);
        other.TextTags = tag;
        DbContext.Advertisements.Add(other);
        await DbContext.SaveChangesAsync();
        await _service.RecalculateAsync();
        var withOther = (await GetAsync("flat-0")).ValueScore;

        await DbContext.Advertisements.Where(x => x.SourceId == "other").ExecuteDeleteAsync();
        await _service.RecalculateAsync();

        Assert.NotNull(withOther);
        Assert.Equal(withOther, (await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldScoreAFlat_WhenItsTextSaysNothingAboutItAsync()
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextTags, DescriptionTags.NoFlatInfo));

        await _service.RecalculateAsync();

        Assert.NotNull((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldCountAFlatOnce_WhenItHasSeveralAdvertisementsAsync()
    {
        await _service.RecalculateAsync();
        var alone = await GetAsync("flat-1");

        // two more advertisements of the cheapest flat: not ranked, and they don't change the others
        var mainId = (await GetAsync("flat-0")).Id;
        for (var i = 0; i < 2; i++)
        {
            var duplicate = Flat($"duplicate-{i}", 100_000);
            duplicate.DuplicateOfId = mainId;
            duplicate.ValueScore = 1;
            DbContext.Advertisements.Add(duplicate);
        }

        await DbContext.SaveChangesAsync();

        var result = await _service.RecalculateAsync();

        Assert.Equal(6, result.Scored);
        Assert.Null((await GetAsync("duplicate-0")).ValueScore);
        var flat = await GetAsync("flat-1");
        Assert.Equal(alone.ValueScore, flat.ValueScore);
        Assert.Equal(alone.ValuePercentile, flat.ValuePercentile);
        Assert.Equal(6, flat.ValuePoolSize);
    }

    [Theory]
    // a flat with a tenant is not compared with, so the five others have too few similar flats
    [InlineData(DescriptionTags.RentedOut, 0)]
    [InlineData(DescriptionTags.NotBuiltYet, 5)]
    public async Task Recalculate_ShouldNotScoreAFlat_WhenAnotherAdvertisementOfItIsRiskyAsync(
        DescriptionTags tag, int scored)
    {
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.FlatRiskTags, tag));

        var result = await _service.RecalculateAsync();

        Assert.Equal(scored, result.Scored);
        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldRankEachDistrictAloneAsync()
    {
        // the flats of another district cost much more, they must not change the position of the flats of Vake
        for (var i = 0; i < 6; i++)
        {
            DbContext.Advertisements.Add(Flat($"old-{i}", 500_000 + i * 10_000, "Old Tbilisi", "Sololaki"));
        }

        await DbContext.SaveChangesAsync();

        var result = await _service.RecalculateAsync();

        Assert.Equal(12, result.Scored);
        var vake = await GetAsync("flat-0");
        var old = await GetAsync("old-0");
        Assert.Equal(6, vake.ValuePoolSize);
        Assert.Equal(6, old.ValuePoolSize);
        Assert.Equal("Saburtalo", vake.ValueArea);
        Assert.Equal("Sololaki", old.ValueArea);
        // the same positions as when Vake is alone: the cheapest flat of its district is the best of it
        Assert.Equal(0.8333m, vake.ValuePercentile);
        Assert.Equal(0.8333m, old.ValuePercentile);
    }

    [Fact]
    public async Task Recalculate_ShouldTakeAwayTheScore_WhenTheFlatHasNoDistrictAsync()
    {
        await _service.RecalculateAsync();
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.District, (string?)null));

        await _service.RecalculateAsync();

        Assert.Null((await GetAsync("flat-0")).ValueScore);
    }

    [Fact]
    public async Task Recalculate_ShouldSaveEveryFlat_WhenTheyDoNotFitInOneBatchAsync()
    {
        const int count = 1_200;
        DbContext.Advertisements.AddRange(
            Enumerable.Range(0, count).Select(i => Flat($"many-{i}", 100_000 + i * 100, "Didube", "Didube")));
        await DbContext.SaveChangesAsync();

        var result = await _service.RecalculateAsync();

        Assert.Equal(count + 6, result.Scored);
        Assert.Equal(count + 6, result.Updated);
        Assert.Equal(count + 6, await DbContext.Advertisements.CountAsync(x => x.ValueScore != null));
        Assert.Equal(0, (await _service.RecalculateAsync()).Updated);
    }
}
