using Laraue.Apps.RealEstate.Contracts;

namespace Laraue.Apps.RealEstate.DataAccess.Models;

public sealed record Image
{
    public long Id { get; set; }
    /// <summary>
    /// Image address.
    /// </summary>
    public string Url { get; init; } = default!;
    
    /// <summary>
    /// Last 200 response of the link.
    /// </summary>
    public DateTime LastAvailableAt { get; init; } = default!;

    /// <summary>
    /// What the model sees on the photo, null until it is recognized.
    /// </summary>
    public PhotoType? PhotoType { get; set; }

    /// <summary>
    /// Finish grade from 1 to 6, only for photos of rooms.
    /// </summary>
    public int? Grade { get; set; }

    /// <summary>
    /// Tells whether two photos are the same picture, null until it is calculated. Zero when the photo has nothing to
    /// compare: it is blank, no longer exists or is not an image.
    /// </summary>
    public long? Fingerprint { get; set; }
}