namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <summary>
/// When two advertisements are about one flat: the parameters are close and the photos are the same.
/// </summary>
public static class DuplicateRules
{
    /// <summary>
    /// The smaller area is at least this part of the bigger one. Sellers write the area of one flat differently.
    /// </summary>
    public const decimal MinAreaRatio = 0.95m;

    /// <summary>
    /// How many first photos of an advertisement are compared.
    /// </summary>
    public const int PhotosCompared = 8;

    /// <summary>
    /// Fingerprints of one picture differ by at most this number of bits of 64.
    /// </summary>
    public const int MaxPhotoDistance = 6;

    /// <summary>
    /// The number of the same photos that is enough when the parameters are close.
    /// </summary>
    public const int MinSamePhotos = 3;

    /// <summary>
    /// The number of the same photos that is enough when the area and the price are equal.
    /// </summary>
    public const int MinSamePhotosOfEqualOffers = 2;
}
