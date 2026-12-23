using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// How many flats a recalculation looked at.
/// </summary>
/// <param name="Scored">Flats that have a score now.</param>
/// <param name="Updated">Flats whose saved score or position changed.</param>
public sealed record ValueScoreResult(int Scored, int Updated);

public interface IValueScoreService
{
    /// <summary>
    /// Scores every flat that can be ranked, finds its position among the flats of its area and saves what changed.
    /// A flat that can't be ranked any more loses its score.
    /// </summary>
    Task<ValueScoreResult> RecalculateAsync(CancellationToken cancellationToken = default);
}

public sealed class ValueScoreService(AdvertisementsDbContext dbContext) : IValueScoreService
{
    /// <summary>
    /// The flats saved in one round trip to the database.
    /// </summary>
    private const int SaveBatchSize = 500;

    /// <summary>
    /// A flat is compared and ranked only with the flats of its district, so the districts are done one by one: the
    /// flats held in memory are those of one district, not all of them, and a flat is compared with no flats of
    /// other districts.
    /// </summary>
    public async Task<ValueScoreResult> RecalculateAsync(CancellationToken cancellationToken = default)
    {
        // a flat that is off sale, not ready or without a district can't be ranked and loses what it had
        var updated = await dbContext.Advertisements
            .Where(x => x.ValueScore != null && (x.ReadyAt == null || x.DeletedAt != null || x.District == null))
            .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.ValueScore, (decimal?)null)
                    .SetProperty(x => x.ValuePercentile, (decimal?)null)
                    .SetProperty(x => x.ValuePoolSize, (int?)null)
                    .SetProperty(x => x.ValueArea, (string?)null),
                cancellationToken);

        var districts = await dbContext.Advertisements
            .Where(x => x.ReadyAt != null && x.DeletedAt == null && x.District != null)
            .Select(x => x.District!)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        var scored = 0;
        foreach (var district in districts)
        {
            var result = await RecalculateDistrictAsync(district, cancellationToken);
            scored += result.Scored;
            updated += result.Updated;
        }

        return new ValueScoreResult(scored, updated);
    }

    private async Task<ValueScoreResult> RecalculateDistrictAsync(string district, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Advertisements
            .AsNoTracking()
            .Where(x => x.District == district && x.ReadyAt != null && x.DeletedAt == null)
            .Select(x => new Row(
                x.Id,
                x.District,
                x.Subdistrict,
                x.Condition,
                x.RenovationRating,
                x.SquareMeterPrice,
                x.Square,
                x.TextAnalyzedAt != null,
                x.TextTags | x.FlatRiskTags,
                x.DuplicateOfId != null,
                new Saved(x.ValueScore, x.ValuePercentile, x.ValuePoolSize, x.ValueArea)))
            .ToArrayAsync(cancellationToken);

        var scores = Score(rows);
        var positions = ValueRanking.Rank(
            rows
                .Where(x => scores.ContainsKey(x.Id))
                .Select(x => new ScoredFlat(x.Id, district, x.Subdistrict, scores[x.Id]))
                .ToArray());

        var changed = new List<(Row Row, Saved Current)>();
        foreach (var row in rows)
        {
            var current = scores.TryGetValue(row.Id, out var score)
                ? positions.TryGetValue(row.Id, out var position)
                    ? new Saved(score, position.Percentile, position.PoolSize, position.Area)
                    : new Saved(score, null, null, null)
                : new Saved(null, null, null, null);

            if (current != row.Saved)
            {
                changed.Add((row, current));
            }
        }

        foreach (var batch in changed.Chunk(SaveBatchSize))
        {
            await SaveAsync(batch, cancellationToken);
        }

        return new ValueScoreResult(scores.Count, changed.Count);
    }

    /// <summary>
    /// Saves the four fields of the flats and nothing else, in one round trip. Flats the context tracks are forgotten
    /// first, so the context must hold no unsaved changes: the service is meant for a scope of its own.
    /// </summary>
    private async Task SaveAsync(IEnumerable<(Row Row, Saved Current)> batch, CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();

        foreach (var (row, current) in batch)
        {
            // the flat is attached as it is saved now, so the fields that change are the only ones written
            var flat = new Advertisement
            {
                Id = row.Id,
                ValueScore = row.Saved.Score,
                ValuePercentile = row.Saved.Percentile,
                ValuePoolSize = row.Saved.PoolSize,
                ValueArea = row.Saved.Area,
            };
            dbContext.Attach(flat);

            flat.ValueScore = current.Score;
            flat.ValuePercentile = current.Percentile;
            flat.ValuePoolSize = current.PoolSize;
            flat.ValueArea = current.Area;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// Scores the flats that can be ranked: on sale, graded, with a description that was read and carries no risky
    /// tag, and with enough similar flats to compare the price with. A flat with several advertisements is counted once,
    /// by its main one, and a risky tag of any of them is a tag of the flat.
    /// </summary>
    private static IReadOnlyDictionary<long, decimal> Score(Row[] rows)
    {
        var graded = rows
            .Where(x => x is { IsDuplicate: false, RenovationRating: not null, SquareMeterPrice: > 0 })
            .ToArray();

        var candidates = graded
            .Where(x => (x.Tags & DescriptionTagExtensions.NotComparable) == 0)
            .Select(ToDistrictFlat)
            .ToArray();

        var subjects = graded
            // the risk is not known until the description is read
            .Where(x => x.IsTextAnalyzed && (x.Tags & DescriptionTagExtensions.Risky) == 0)
            .Select(ToDistrictFlat)
            .ToArray();

        return DistrictScorer.Score(candidates, subjects);
    }

    private static DistrictFlat ToDistrictFlat(Row row)
    {
        return new DistrictFlat(
            row.Id, row.Subdistrict, row.RenovationRating!.Value, row.SquareMeterPrice, row.Square);
    }

    private sealed record Saved(decimal? Score, decimal? Percentile, int? PoolSize, string? Area);

    private sealed record Row(
        long Id,
        string? District,
        string? Subdistrict,
        string? Condition,
        decimal? RenovationRating,
        decimal SquareMeterPrice,
        decimal Square,
        bool IsTextAnalyzed,
        DescriptionTags Tags,
        bool IsDuplicate,
        Saved Saved);
}
