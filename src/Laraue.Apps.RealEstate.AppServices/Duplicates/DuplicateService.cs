using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <param name="Duplicates">Advertisements that repeat another one now.</param>
/// <param name="Updated">Advertisements whose saved main one or risky tags of the flat changed.</param>
public sealed record DuplicateResult(int Duplicates, int Updated);

public interface IDuplicateService
{
    /// <summary>
    /// Finds the advertisements of one flat among the shown ones, saves the main one of each and the risky tags they
    /// have together.
    /// </summary>
    Task<DuplicateResult> RecalculateAsync(CancellationToken cancellationToken = default);
}

public sealed class DuplicateService(AdvertisementsDbContext dbContext) : IDuplicateService
{
    public async Task<DuplicateResult> RecalculateAsync(CancellationToken cancellationToken = default)
    {
        var advertisements = await dbContext.Advertisements
            .Where(x => x.ReadyAt != null && x.DeletedAt == null)
            .Select(x => new
            {
                RiskTags = x.TextTags & DescriptionTagExtensions.Risky,
                Candidate = new DuplicateCandidate(
                    x.Id,
                    x.FloorNumber,
                    x.TotalFloorsNumber,
                    x.Square,
                    x.TotalPrice,
                    x.TextAnalyzedAt == null || (x.TextTags & DescriptionTagExtensions.Risky) != 0,
                    x.RenovationRating != null,
                    x.UpdatedAt),
            })
            .ToArrayAsync(cancellationToken);
        var candidates = advertisements.Select(x => x.Candidate).ToArray();

        var similarIds = DuplicateFinder.GetSimilarPairs(candidates)
            .SelectMany(x => new[] { x.First.Id, x.Second.Id })
            .ToHashSet();
        var fingerprints = await GetFingerprintsAsync(similarIds, cancellationToken);

        var mainIds = DuplicateFinder.FindMain(candidates
            .Where(x => fingerprints.ContainsKey(x.Id))
            .Select(x => x with { Fingerprints = fingerprints[x.Id] })
            .ToArray());

        var riskTags = advertisements.ToDictionary(x => x.Candidate.Id, x => x.RiskTags);
        var states = new Dictionary<long, GroupState>();
        foreach (var group in mainIds.GroupBy(x => x.Value, x => x.Key))
        {
            var flatTags = group.Aggregate(riskTags[group.Key], (tags, id) => tags | riskTags[id]);
            states.Add(group.Key, new GroupState(null, flatTags));
            foreach (var id in group)
            {
                states.Add(id, new GroupState(group.Key, flatTags));
            }
        }

        return new DuplicateResult(mainIds.Count, await SaveAsync(states, cancellationToken));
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

    private async Task<int> SaveAsync(
        IReadOnlyDictionary<long, GroupState> states,
        CancellationToken cancellationToken)
    {
        // the ones that were removed from the site or have no duplicates any more are here too
        var saved = await dbContext.Advertisements
            .Where(x => x.DuplicateOfId != null || x.FlatRiskTags != DescriptionTags.None)
            .Select(x => new { x.Id, State = new GroupState(x.DuplicateOfId, x.FlatRiskTags) })
            .ToDictionaryAsync(x => x.Id, x => x.State, cancellationToken);

        var changed = states.Keys
            .Union(saved.Keys)
            .Select(id => new { Id = id, State = states.GetValueOrDefault(id, GroupState.Single) })
            .Where(x => x.State != saved.GetValueOrDefault(x.Id, GroupState.Single))
            .ToArray();

        foreach (var group in changed.GroupBy(x => x.State, x => x.Id))
        {
            var ids = group.ToArray();
            await dbContext.Advertisements
                .Where(x => ids.Contains(x.Id))
                .ExecuteUpdateAsync(
                    update => update
                        .SetProperty(x => x.DuplicateOfId, group.Key.MainId)
                        .SetProperty(x => x.FlatRiskTags, group.Key.FlatRiskTags),
                    cancellationToken);
        }

        return changed.Length;
    }

    /// <summary>
    /// What is saved about the group of an advertisement.
    /// </summary>
    private sealed record GroupState(long? MainId, DescriptionTags FlatRiskTags)
    {
        /// <summary>
        /// An advertisement without duplicates.
        /// </summary>
        public static GroupState Single { get; } = new(null, DescriptionTags.None);
    }
}
