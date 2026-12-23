using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Stats;

[IntegrationTest]
public sealed class AdvertisementStatsServiceTests : TestWithDatabase
{
    private static readonly DateTime Ready = new(2022, 01, 05, 0, 0, 0, DateTimeKind.Utc);

    private readonly AdvertisementStatsService _service;

    public AdvertisementStatsServiceTests()
    {
        _service = new AdvertisementStatsService(
            ServiceCollection.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
    }

    [Fact]
    public async Task GetStats_ShouldCountOnlyShownFlats_WhenSomeAreRemovedOrNotReadyAsync()
    {
        await AddAsync("1", readyAt: Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen, PhotoType.Room);
        await AddAsync("2", readyAt: Ready, deletedAt: null, analyzed: false, PhotoType.Bathroom);
        await AddAsync("3", readyAt: Ready, deletedAt: Ready.AddDays(1), analyzed: true, PhotoType.Kitchen);
        await AddAsync("4", readyAt: null, deletedAt: null, analyzed: true, PhotoType.Kitchen);

        var stats = await _service.GetStatsAsync();

        Assert.Equal(new AdvertisementStatsDto(Flats: 2, PhotosAnalyzed: 3, DescriptionsRead: 1, FlatsWithRiskFlags: 1), stats);
    }

    [Fact]
    public async Task GetStats_ShouldCountFlatsThatTrustedSearchHides_WhenSomeHaveRiskFlagsAsync()
    {
        await AddAsync("1", Ready, deletedAt: null, analyzed: true, DescriptionTags.OwnerDirect);
        await AddAsync("2", Ready, deletedAt: null, analyzed: true, DescriptionTags.DeveloperListing);
        await AddAsync("3", Ready, deletedAt: null, analyzed: true, DescriptionTags.RentedOut | DescriptionTags.UrgentSale);
        await AddAsync("4", Ready, deletedAt: null, analyzed: false, DescriptionTags.None);
        await AddAsync("5", Ready, deletedAt: Ready.AddDays(1), analyzed: true, DescriptionTags.RentedOut);

        var stats = await _service.GetStatsAsync();

        Assert.Equal(4, stats.Flats);
        Assert.Equal(3, stats.FlatsWithRiskFlags);
    }

    [Fact]
    public async Task GetStats_ShouldCountAFlatOnce_WhenItHasSeveralAdvertisementsAsync()
    {
        await AddAsync("1", Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen);
        await AddAsync("2", Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen);
        var mainId = DbContext.Advertisements.Single(x => x.SourceId == "1").Id;
        await DbContext.Advertisements.ExecuteUpdateAsync(
            x => x.SetProperty(y => y.FlatRiskTags, DescriptionTags.RentedOut));
        await DbContext.Advertisements
            .Where(x => x.SourceId == "2")
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DuplicateOfId, mainId));

        var stats = await _service.GetStatsAsync();

        // both advertisements were looked at
        Assert.Equal(new AdvertisementStatsDto(Flats: 1, PhotosAnalyzed: 2, DescriptionsRead: 2, FlatsWithRiskFlags: 1), stats);
    }

    [Fact]
    public async Task GetStats_ShouldCountRecognizedPhotosOnly_WhenSomeAreNotRecognizedYetAsync()
    {
        await AddAsync("1", readyAt: Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen, null, PhotoType.FloorPlan);

        var stats = await _service.GetStatsAsync();

        Assert.Equal(2, stats.PhotosAnalyzed);
    }

    [Fact]
    public async Task GetStats_ShouldKeepTheNumbers_WhenAskedAgainSoonAsync()
    {
        await AddAsync("1", readyAt: Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen);
        var first = await _service.GetStatsAsync();

        await AddAsync("2", readyAt: Ready, deletedAt: null, analyzed: true, PhotoType.Kitchen);
        var second = await _service.GetStatsAsync();

        Assert.Equal(1, first.Flats);
        Assert.Equal(first, second);
    }

    private Task AddAsync(
        string sourceId,
        DateTime? readyAt,
        DateTime? deletedAt,
        bool analyzed,
        params PhotoType?[] photos)
    {
        return AddAsync(sourceId, readyAt, deletedAt, analyzed, DescriptionTags.None, photos);
    }

    private async Task AddAsync(
        string sourceId,
        DateTime? readyAt,
        DateTime? deletedAt,
        bool analyzed,
        DescriptionTags tags,
        params PhotoType?[] photos)
    {
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = Ready,
            SourceId = sourceId,
            CityId = 1,
            Square = 40,
            ReadyAt = readyAt,
            DeletedAt = deletedAt,
            TextAnalyzedAt = analyzed ? Ready : null,
            TextTags = tags,
            LinkedImages = photos
                .Select((type, index) => new AdvertisementImage
                {
                    Image = new Image { Url = $"https://photos/{sourceId}/{index}", PhotoType = type },
                })
                .ToList(),
        });
        await DbContext.SaveChangesAsync();
    }
}
