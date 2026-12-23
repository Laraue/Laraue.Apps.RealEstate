namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <summary>
/// What is known about an advertisement when its duplicates are looked for.
/// </summary>
/// <param name="IsRisky">The advertisement has a risk flag, or its text was not read yet.</param>
/// <param name="IsGraded">The renovation of the flat has a grade, only such advertisements are ranked.</param>
public sealed record DuplicateCandidate(
    long Id,
    int FloorNumber,
    int TotalFloorsNumber,
    decimal Square,
    decimal TotalPrice,
    bool IsRisky,
    bool IsGraded,
    DateTime UpdatedAt)
{
    /// <summary>
    /// Fingerprints of the first photos, without the photos that have nothing to compare.
    /// </summary>
    public IReadOnlyList<long> Fingerprints { get; init; } = [];
}
