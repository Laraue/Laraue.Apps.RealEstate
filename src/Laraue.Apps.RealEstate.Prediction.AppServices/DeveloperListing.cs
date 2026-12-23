using Laraue.Apps.RealEstate.Contracts;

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
    /// Empty fields mean something else on another source (land on tbilisi-rent.ge, or a field the source does not have),
    /// so a source has no developer listings until it gets a rule of its own.
    /// </summary>
    public static bool Matches(
        AdvertisementSource source, int floorNumber, string? condition, string? buildingStatus)
    {
        return source == AdvertisementSource.SsGe
            && floorNumber == 0
            && string.IsNullOrWhiteSpace(condition)
            && string.IsNullOrWhiteSpace(buildingStatus);
    }
}
