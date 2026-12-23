using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <param name="Duplicates">Advertisements that repeat another one now.</param>
/// <param name="Updated">Advertisements whose saved main one changed.</param>
public sealed record DuplicateResult(int Duplicates, int Updated);

public interface IDuplicateService
{
    /// <summary>
    /// Finds the advertisements of one flat among the shown ones and saves the main one of each.
    /// </summary>
    Task<DuplicateResult> RecalculateAsync(CancellationToken cancellationToken = default);
}

public sealed class DuplicateService(AdvertisementsDbContext dbContext) : IDuplicateService
{
    public async Task<DuplicateResult> RecalculateAsync(CancellationToken cancellationToken = default)
    {
        var candidates = await dbContext.Advertisements
            .Where(x => x.ReadyAt != null && x.DeletedAt == null)
            .Select(x => new DuplicateCandidate(
                x.Id,
                x.FloorNumber,
                x.TotalFloorsNumber,
                x.Square,
                x.TotalPrice,
                x.TextAnalyzedAt == null || (x.TextTags & DescriptionTagExtensions.Risky) != 0,
                x.RenovationRating != null,
                x.UpdatedAt))
            .ToArrayAsync(cancellationToken);

        var similarIds = DuplicateFinder.GetSimilarPairs(candidates)
            .SelectMany(x => new[] { x.First.Id, x.Second.Id })
            .ToHashSet();
        var fingerprints = await GetFingerprintsAsync(similarIds, cancellationToken);

        var mainIds = DuplicateFinder.FindMain(candidates
            .Where(x => fingerprints.ContainsKey(x.Id))
            .Select(x => x with { Fingerprints = fingerprints[x.Id] })
            .ToArray());

        return new DuplicateResult(mainIds.Count, await SaveAsync(mainIds, cancellationToken));
    }

    private async Task<Dictionary<long, long[]>> GetFingerprintsAsync(
        HashSet<long> advertisementIds,
        CancellationToken cancellationToken)
    {
        var photos = await dbContext.AdvertisementImages
            .Where(x => advertisementIds.Contains(x.AdvertisementId))
            .Select(x => new { x.AdvertisementId, x.ImageId, x.Image.Fingerprint })
            .ToListAsync(cancellationToken);

        return photos
            .GroupBy(x => x.AdvertisementId)
            .ToDictionary(
                x => x.Key,
                x => x
                    .OrderBy(photo => photo.ImageId)
                    .Take(DuplicateRules.PhotosCompared)
                    .Select(photo => photo.Fingerprint)
                    // zero is a photo with nothing to compare
                    .Where(fingerprint => fingerprint is not (null or 0))
                    .Select(fingerprint => fingerprint!.Value)
                    .ToArray());
    }

    private async Task<int> SaveAsync(IReadOnlyDictionary<long, long> mainIds, CancellationToken cancellationToken)
    {
        // the ones that were removed from the site or have no duplicates any more are here too
        var saved = await dbContext.Advertisements
            .Where(x => x.DuplicateOfId != null)
            .Select(x => new { x.Id, x.DuplicateOfId })
            .ToDictionaryAsync(x => x.Id, x => x.DuplicateOfId, cancellationToken);

        var changed = mainIds.Keys
            .Union(saved.Keys)
            .Select(id => new
            {
                Id = id,
                MainId = mainIds.TryGetValue(id, out var mainId) ? mainId : (long?)null,
            })
            .Where(x => x.MainId != saved.GetValueOrDefault(x.Id))
            .ToArray();

        foreach (var group in changed.GroupBy(x => x.MainId))
        {
            var ids = group.Select(x => x.Id).ToArray();
            await dbContext.Advertisements
                .Where(x => ids.Contains(x.Id))
                .ExecuteUpdateAsync(
                    update => update.SetProperty(x => x.DuplicateOfId, group.Key),
                    cancellationToken);
        }

        return changed.Length;
    }
}
