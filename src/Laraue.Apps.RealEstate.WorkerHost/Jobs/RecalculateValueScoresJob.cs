using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Laraue.Core.Extensions.Hosting;

namespace Laraue.Apps.RealEstate.WorkerHost.Jobs;

/// <summary>
/// Scores the flats for the "best value" order and finds the position of each among the flats of its area. A new flat,
/// a new grade or a new description changes the prices others are compared with, so all flats are scored each time and
/// only the changed ones are saved.
/// </summary>
public sealed class RecalculateValueScoresJob(
    IValueScoreService valueScoreService,
    ILogger<RecalculateValueScoresJob> logger)
    : BaseJob
{
    private static readonly TimeSpan WaitUntilNextFire = TimeSpan.FromMinutes(10);

    public override async Task<TimeSpan> ExecuteAsync(
        JobState<EmptyJobData> jobState,
        CancellationToken stoppingToken = default)
    {
        var result = await valueScoreService.RecalculateAsync(stoppingToken);

        logger.LogInformation(
            "Value scores calculated for {Scored} flats, {Updated} changed", result.Scored, result.Updated);

        return WaitUntilNextFire;
    }
}
