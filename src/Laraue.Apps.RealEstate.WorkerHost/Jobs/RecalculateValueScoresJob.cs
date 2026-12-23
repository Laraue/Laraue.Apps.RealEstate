using Laraue.Apps.RealEstate.AppServices.Duplicates;
using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Laraue.Core.Extensions.Hosting;

namespace Laraue.Apps.RealEstate.WorkerHost.Jobs;

/// <summary>
/// Scores the flats for the "best value" order and finds the position of each among the flats of its area. A new flat,
/// a new grade or a new description changes the prices others are compared with, so all flats are scored each time and
/// only the changed ones are saved. The advertisements of one flat are found first.
/// </summary>
public sealed class RecalculateValueScoresJob(
    IDuplicateService duplicateService,
    IValueScoreService valueScoreService,
    ILogger<RecalculateValueScoresJob> logger)
    : BaseJob
{
    private static readonly TimeSpan WaitUntilNextFire = TimeSpan.FromMinutes(10);

    public override async Task<TimeSpan> ExecuteAsync(
        JobState<EmptyJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        var duplicates = await duplicateService.RecalculateAsync(stoppingToken);

        logger.LogInformation(
            "Found {Duplicates} duplicates, {Updated} changed", duplicates.Duplicates, duplicates.Updated);

        var result = await valueScoreService.RecalculateAsync(stoppingToken);

        logger.LogInformation(
            "Value scores calculated for {Scored} flats, {Updated} changed", result.Scored, result.Updated);

        return WaitUntilNextFire;
    }
}
