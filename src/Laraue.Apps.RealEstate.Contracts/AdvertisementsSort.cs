namespace Laraue.Apps.RealEstate.Contracts;

public enum AdvertisementsSort
{
    UpdatedAt,
    SquareMeterPrice,
    Square,
    TotalPrice,
    RenovationRating,
    RoomsCount,

    /// <summary>
    /// By the value score: the grade and the price against similar flats. Flats that are not ranked go last.
    /// </summary>
    BestValue,
}