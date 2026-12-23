namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// Tells the advertisements of a developer's project from those of one flat.
/// </summary>
public static class DeveloperListing
{
    /// <summary>
    /// A seller of one flat states its floor, its condition or the state of the building. Developers that post
    /// a project on home.ss.ge leave all three empty (no floor is 0), often without any text and with renderings instead
    /// of photos, so neither model can recognize them.
    /// </summary>
    public static bool Matches(int floorNumber, string? condition, string? buildingStatus)
    {
        return floorNumber == 0 && string.IsNullOrWhiteSpace(condition) && string.IsNullOrWhiteSpace(buildingStatus);
    }
}
