using Laraue.Apps.RealEstate.AppServices.Duplicates;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Duplicates;

[IntegrationTest]
public sealed class DuplicateServiceTests : TestWithDatabase
{
    private static readonly long?[] Photos = [0x00000000FFFFFFFF, 0x0000FFFF0000FFFF, 0x00FF00FF00FF00FF];
    private static readonly DateTime Now = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

    private readonly DuplicateService _service;

    public DuplicateServiceTests()
    {
        _service = new DuplicateService(DbContext);
    }

    private async Task AddFlatAsync(
        string sourceId,
        decimal price,
        long?[]? photos = null,
        Action<Advertisement>? configure = null)
    {
        var flat = new Advertisement
        {
            SourceId = sourceId,
            CityId = 1,
            Square = 60,
            TotalPrice = price,
            FloorNumber = 3,
            TotalFloorsNumber = 9,
            RenovationRating = 5,
            UpdatedAt = Now,
            ReadyAt = Now,
            TextAnalyzedAt = Now,
        };
        configure?.Invoke(flat);
        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        // one by one, the order of the photos is the order of their ids
        var number = 0;
        foreach (var photo in photos ?? Photos)
        {
            flat.LinkedImages.Add(new AdvertisementImage
            {
                Image = new Image { Url = $"https://photos/{sourceId}/{number++}", Fingerprint = photo },
            });
            await DbContext.SaveChangesAsync();
        }

        DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// The source id of the main advertisement, null when the advertisement is not a duplicate.
    /// </summary>
    private async Task<string?> GetMainAsync(string sourceId)
    {
        var mainId = await DbContext.Advertisements
            .Where(x => x.SourceId == sourceId)
            .Select(x => x.DuplicateOfId)
            .SingleAsync();

        return await DbContext.Advertisements
            .Where(x => x.Id == mainId)
            .Select(x => x.SourceId)
            .SingleOrDefaultAsync();
    }

    [Fact]
    public async Task Recalculate_SavesTheMainAdvertisement()
    {
        await AddFlatAsync("dear", 110_000);
        await AddFlatAsync("cheap", 100_000);
        await AddFlatAsync("other", 100_000, [1, 2, 4]);

        var result = await _service.RecalculateAsync();

        Assert.Equal(new DuplicateResult(1, 1), result);
        Assert.Equal("cheap", await GetMainAsync("dear"));
        Assert.Null(await GetMainAsync("cheap"));
        Assert.Null(await GetMainAsync("other"));
    }

    [Fact]
    public async Task Recalculate_WhenNothingChanged_SavesNothing()
    {
        await AddFlatAsync("1", 110_000);
        await AddFlatAsync("2", 100_000);
        await _service.RecalculateAsync();

        Assert.Equal(new DuplicateResult(1, 0), await _service.RecalculateAsync());
    }

    [Fact]
    public async Task Recalculate_WhenTheMainOneIsArchived_ChoosesAnother()
    {
        await AddFlatAsync("1", 100_000);
        await AddFlatAsync("2", 110_000);
        await AddFlatAsync("3", 120_000);
        await _service.RecalculateAsync();
        Assert.Equal("1", await GetMainAsync("3"));

        await DbContext.Advertisements
            .Where(x => x.SourceId == "1")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DeletedAt, Now));
        await _service.RecalculateAsync();

        Assert.Null(await GetMainAsync("2"));
        Assert.Equal("2", await GetMainAsync("3"));
    }

    [Fact]
    public async Task Recalculate_WhenADuplicateIsArchived_ForgetsItsMainOne()
    {
        await AddFlatAsync("1", 100_000);
        await AddFlatAsync("2", 110_000);
        await _service.RecalculateAsync();

        await DbContext.Advertisements
            .Where(x => x.SourceId == "2")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DeletedAt, Now));

        Assert.Equal(new DuplicateResult(0, 1), await _service.RecalculateAsync());
        Assert.Null(await GetMainAsync("2"));
    }

    [Theory]
    [InlineData(DescriptionTags.RentedOut, "dear")]
    [InlineData(DescriptionTags.OwnerDirect, "cheap")]
    public async Task Recalculate_PrefersAnAdvertisementWithoutRiskFlags(DescriptionTags tag, string main)
    {
        await AddFlatAsync("cheap", 100_000, configure: x => x.TextTags = tag);
        await AddFlatAsync("dear", 110_000);

        await _service.RecalculateAsync();

        Assert.Equal(main == "dear" ? "dear" : null, await GetMainAsync("cheap"));
        Assert.Equal(main == "cheap" ? "cheap" : null, await GetMainAsync("dear"));
    }

    private Task<DescriptionTags[]> GetFlatRiskTagsAsync()
    {
        return DbContext.Advertisements.OrderBy(x => x.SourceId).Select(x => x.FlatRiskTags).ToArrayAsync();
    }

    [Fact]
    public async Task Recalculate_RiskyTagsOfOneAdvertisement_AreTheTagsOfTheFlat()
    {
        await AddFlatAsync("1", 100_000, configure: x => x.TextTags = DescriptionTags.NotBuiltYet);
        await AddFlatAsync("2", 100_000, configure: x =>
            x.TextTags = DescriptionTags.RentedOut | DescriptionTags.FurnitureIncluded);
        await AddFlatAsync("3", 110_000);
        await AddFlatAsync("4", 100_000, [1, 2, 4], x => x.TextTags = DescriptionTags.RentedOut);

        Assert.Equal(new DuplicateResult(2, 3), await _service.RecalculateAsync());

        // the fourth one is another flat, its own tags are enough
        const DescriptionTags flat = DescriptionTags.NotBuiltYet | DescriptionTags.RentedOut;
        Assert.Equal([flat, flat, flat, DescriptionTags.None], await GetFlatRiskTagsAsync());
        Assert.Equal(new DuplicateResult(2, 0), await _service.RecalculateAsync());
    }

    [Fact]
    public async Task Recalculate_WhenTheRiskyAdvertisementIsArchived_ForgetsItsTags()
    {
        await AddFlatAsync("1", 100_000);
        await AddFlatAsync("2", 100_000);
        await AddFlatAsync("3", 100_000, configure: x => x.TextTags = DescriptionTags.NotBuiltYet);
        await _service.RecalculateAsync();

        await DbContext.Advertisements
            .Where(x => x.SourceId == "3")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DeletedAt, Now));
        await _service.RecalculateAsync();

        Assert.All(await GetFlatRiskTagsAsync(), tags => Assert.Equal(DescriptionTags.None, tags));
    }

    [Fact]
    public async Task Recalculate_PhotosWithoutFingerprint_AreNotTheSame()
    {
        await AddFlatAsync("1", 100_000, [0, 0, 0, null, null]);
        await AddFlatAsync("2", 100_000, [0, 0, 0, null, null]);

        Assert.Equal(0, (await _service.RecalculateAsync()).Duplicates);
    }

    [Fact]
    public async Task Recalculate_ComparesTheFirstPhotosOnly()
    {
        long?[] own = [1, 2, 4, 8, 16, 32, 64, 128];
        await AddFlatAsync("1", 100_000);
        await AddFlatAsync("2", 100_000, [..own, ..Photos]);

        Assert.Equal(0, (await _service.RecalculateAsync()).Duplicates);
    }
}
