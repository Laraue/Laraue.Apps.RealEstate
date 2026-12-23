namespace Laraue.Apps.RealEstate.AppServices.Duplicates;

/// <summary>
/// When two advertisements are worth comparing by photos: the same floor, the same number of floors and close areas.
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
}
