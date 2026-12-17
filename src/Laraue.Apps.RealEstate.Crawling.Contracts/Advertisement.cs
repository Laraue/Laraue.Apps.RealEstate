using Laraue.Apps.RealEstate.Contracts;

namespace Laraue.Apps.RealEstate.Crawling.Contracts;

/// <summary>
/// An advertisement parsed from a source.
/// </summary>
public sealed record Advertisement
{
    /// <summary>
    /// Identifier of the advertisement on the source.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Link to the advertisement, relative to the source.
    /// </summary>
    public required string Link { get; init; }

    /// <summary>
    /// Price in USD.
    /// </summary>
    public required decimal TotalPrice { get; init; }

    /// <summary>
    /// Price as listed, in <see cref="Currency"/>.
    /// </summary>
    public required decimal ListedPrice { get; init; }

    public required Currency Currency { get; init; }

    public int RoomsCount { get; init; }

    /// <summary>
    /// The apartments square, m2.
    /// </summary>
    public required decimal Square { get; init; }

    public int FloorNumber { get; init; }

    public int TotalFloorsNumber { get; init; }

    public string? ShortDescription { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public DateTime? PublishedAt { get; init; }

    public string[] ImageLinks { get; init; } = [];

    public FlatType FlatType { get; init; }

    public TransportStop[] TransportStops { get; init; } = [];

    public string? District { get; init; }

    public string? Subdistrict { get; init; }

    public string? Street { get; init; }

    public string? HouseNumber { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public string? Condition { get; init; }

    public string? BuildingStatus { get; init; }
}
