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

    private static Advertisement Flat(string sourceId, decimal price)
    {
        return new Advertisement
        {
            SourceId = sourceId,
            CityId = 1,
            District = "Vake",
            Subdistrict = "Saburtalo",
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

    [Fact]
    public async Task Recalculate_ShouldTakeAwayTheScore_WhenTheFlatStopsBeingRankedAsync()
    {
        await _service.RecalculateAsync();
        await DbContext.Advertisements
            .Where(x => x.SourceId == "flat-0")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.TextTags, DescriptionTags.RentedOut));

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

    [Fact]
    public async Task Recalculate_ShouldNotCompareWithAFlatWithATenantAsync()
    {
        // a seventh, cheap flat with a tenant must not pull the price of similar flats down
        var rented = Flat("rented", 20_000);
        rented.TextTags = DescriptionTags.RentedOut;
        DbContext.Advertisements.Add(rented);
        await DbContext.SaveChangesAsync();
        await _service.RecalculateAsync();
        var withTenant = (await GetAsync("flat-0")).ValueScore;

        await DbContext.Advertisements.Where(x => x.SourceId == "rented").ExecuteDeleteAsync();
        await _service.RecalculateAsync();

        Assert.Equal(withTenant, (await GetAsync("flat-0")).ValueScore);
    }
}
