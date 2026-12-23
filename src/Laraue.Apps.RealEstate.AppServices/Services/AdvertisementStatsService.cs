using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Laraue.Apps.RealEstate.AppServices.Services;

public sealed class AdvertisementStatsService : IAdvertisementStatsService
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public AdvertisementStatsService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<AdvertisementStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        return (await _cache.GetOrCreateAsync(
            "Stats",
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = KeepFor;

                await using var scope = _scopeFactory.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();

                var shown = dbContext.Advertisements
                    .AsNoTracking()
                    .Where(x => x.ReadyAt != null && x.DeletedAt == null);

                var mains = shown.WhereMainAndShown();

                var flats = await mains.CountAsync(cancellationToken);
                var read = await shown.CountAsync(x => x.TextAnalyzedAt != null, cancellationToken);
                var trusted = await mains.CountAsync(
                    x => x.TextAnalyzedAt != null && ((x.TextTags | x.FlatRiskTags) & DescriptionTagExtensions.Risky) == 0,
                    cancellationToken);
                var photos = await shown
                    .SelectMany(x => x.LinkedImages)
                    .Where(x => x.Image.PhotoType != null)
                    .Select(x => x.ImageId)
                    .Distinct()
                    .CountAsync(cancellationToken);

                return new AdvertisementStatsDto(flats, photos, read, flats - trusted);
            }))!;
    }
}
