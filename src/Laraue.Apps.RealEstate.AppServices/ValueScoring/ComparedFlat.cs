namespace Laraue.Apps.RealEstate.AppServices.ValueScoring;

/// <summary>
/// What is needed of a flat to compare its price with the price of other flats.
/// </summary>
public sealed record ComparedFlat(
    long Id,
    string? District,
    string? Subdistrict,
    string? Condition,
    decimal? RenovationRating,
    decimal SquareMeterPrice,
    decimal Square);

/// <summary>
/// The flats a flat is compared with, and the area they are from.
/// </summary>
public sealed record FlatPeers(string Area, IReadOnlyList<ComparedFlat> Flats);
