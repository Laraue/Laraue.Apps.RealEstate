using System.Text.Json.Serialization;

namespace Laraue.Apps.RealEstate.Contracts;

public sealed record AdvertisementDto
{
    public required long Id { get; init; }
    
    public required string SourceId { get; init; } = default!;
    
    public required AdvertisementSource SourceType { get; init; }

    /// <summary>
    /// The name of the site the flat was found on, to show it as is.
    /// </summary>
    public required string SourceName { get; init; }

    public required string Link { get; init; }

    public required decimal Square { get; init; }

    public required int RoomsCount { get; set; }

    public required int FloorNumber { get; init; }

    public required int TotalFloorsNumber { get; init; }
    
    public required decimal TotalPrice { get; init; }
    
    public required decimal SquareMeterPrice { get; init; }
    
    public required decimal? RenovationRating { get; init; }

    public required RatingConfidence RatingConfidence { get; init; }

    public required bool IsDesign { get; init; }

    /// <summary>
    /// The tags set by the description, as the model calls them (<c>rented_out</c>), with the risky tags of the other
    /// advertisements of the same flat. Empty when none is set.
    /// </summary>
    public IReadOnlyList<string> Tags => TextTags.ToNames();

    /// <summary>
    /// False until the description is tagged: no tags then does not mean a clean description.
    /// </summary>
    public required bool IsTextAnalyzed { get; init; }

    /// <summary>
    /// The bits behind <see cref="Tags"/>. Not part of the JSON, and not <c>required</c>: the serializer refuses
    /// a required property that it ignores.
    /// </summary>
    [JsonIgnore]
    public DescriptionTags TextTags { get; init; }

    public required DateTime UpdatedAt { get; init; }
    public required DateTime CrawledAt { get; init; }
    public required DateTime FirstTimeCrawledAt { get; init; }
    public required string? ShortDescription { get; init; }
    public required long? HouseId { get; init; }
    public required string? HouseNumber { get; init; }
    public required string? Address { get; init; }
    public required string? CityName { get; init; }
    public required string? District { get; init; }
    public required string? Subdistrict { get; init; }
    public required DateTime? PublishedAt { get; init; }

    /// <summary>
    /// Condition stated by the seller.
    /// </summary>
    public required string? Condition { get; init; }

    public required string? BuildingStatus { get; init; }
    /// <summary>
    /// What the flat would cost at the median square meter price of similar flats.
    /// </summary>
    public decimal? PredictedMarketPrice { get; set; }

    public int? ComparedFlatsCount { get; set; }

    public string? ComparedArea { get; set; }

    /// <summary>
    /// The share of the ranked flats of <see cref="ValueArea"/> that score lower than this one, from 0 to 1.
    /// Null when the flat is not ranked: no grade, a risky description tag or too few flats to rank among.
    /// </summary>
    public decimal? ValuePercentile { get; init; }

    /// <summary>
    /// The number of ranked flats in <see cref="ValueArea"/>, this flat included.
    /// </summary>
    public int? ValuePoolSize { get; init; }

    /// <summary>
    /// The subdistrict, or the district when the subdistrict has too few ranked flats, the position is among.
    /// </summary>
    public string? ValueArea { get; init; }

    /// <summary>
    /// The main advertisement of the same flat, only that one is ranked. Null when this is the main one or the only one.
    /// </summary>
    public long? DuplicateOfId { get; init; }

    /// <summary>
    /// How many more advertisements the flat has. Set in the list only.
    /// </summary>
    public int? OtherAdvertisementsCount { get; set; }

    /// <summary>
    /// The other advertisements of the flat, the main one first. Set for one flat only, null in the list.
    /// </summary>
    public IReadOnlyList<OtherAdvertisementDto>? OtherAdvertisements { get; init; }

    public required IEnumerable<AdvertisementMetroStationDto> MetroStations { get; init; }
    public required IEnumerable<AdvertisementImageDto> Images { get; init; }
}