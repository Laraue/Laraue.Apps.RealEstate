namespace Laraue.Apps.RealEstate.Contracts;

public record AdvertisementImageDto
{
    public required string Url { get; init; }
    public string? Description { get; init; }

    /// <summary>
    /// What the model sees on the photo. Only the flat endpoint sets it: the list would carry it for
    /// every photo of every flat on a page, and nobody reads it there.
    /// </summary>
    public PhotoType? Type { get; init; }

    /// <summary>
    /// Finish grade from 1 to 6, only for photos of rooms, and only on the flat endpoint.
    /// </summary>
    public int? Grade { get; init; }
}