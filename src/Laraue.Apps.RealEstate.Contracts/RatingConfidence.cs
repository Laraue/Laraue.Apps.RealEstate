namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// How far the photos of a flat can be trusted to show its finish.
/// </summary>
public enum RatingConfidence
{
    /// <summary>No photo could be graded.</summary>
    None,
    /// <summary>Neither the kitchen nor the bathroom is shown.</summary>
    Low,
    /// <summary>The kitchen or the bathroom is shown.</summary>
    Medium,
    /// <summary>Both are shown, with at least four graded photos.</summary>
    High,
}
