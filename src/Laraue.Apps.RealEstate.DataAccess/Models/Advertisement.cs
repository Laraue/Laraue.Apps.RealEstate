using System.ComponentModel.DataAnnotations;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.Contracts;

namespace Laraue.Apps.RealEstate.DataAccess.Models;

public sealed class Advertisement
{
    public long Id { get; set; }

    public string SourceId { get; set; } = string.Empty;
    
    public string Link { get; set; } = string.Empty!;
    
    public AdvertisementSource SourceType { get; set; }
    
    public decimal Square { get; set; }

    public int RoomsCount { get; set; }

    public int FloorNumber { get; set; }

    public int TotalFloorsNumber { get; set; }

    public string? ShortDescription { get; set; }
    
    /// <summary>
    /// Price in USD, the currency all listings are compared in.
    /// </summary>
    public decimal TotalPrice { get; set; }

    /// <summary>
    /// Price as the seller listed it, in <see cref="Currency"/>.
    /// </summary>
    public decimal ListedPrice { get; set; }

    public Currency Currency { get; set; }

    public long CityId { get; set; }
    public City? City { get; set; }

    [MaxLength(200)]
    public string? District { get; set; }

    [MaxLength(200)]
    public string? Subdistrict { get; set; }

    /// <summary>
    /// Street name, also set when the house number is unknown and there is no <see cref="House"/>.
    /// </summary>
    [MaxLength(500)]
    public string? Street { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    /// <summary>
    /// Condition stated by the seller, e.g. "Newly renovated".
    /// </summary>
    [MaxLength(100)]
    public string? Condition { get; set; }

    /// <summary>
    /// Building status stated by the seller, e.g. "New building".
    /// </summary>
    [MaxLength(100)]
    public string? BuildingStatus { get; set; }

    /// <summary>
    /// Date when the advertisement was first published on the site.
    /// </summary>
    public DateTime? PublishedAt { get; set; }

    public decimal SquareMeterPrice
    {
        get => Square > 0 ? TotalPrice / Square : 0;
        // ReSharper disable once ValueParameterNotUsed EF Core limitation
        private set {}
    }

    /// <summary>
    /// Date from the advertisement, when it was updated on the site.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
    
    /// <summary>
    /// Date when advertisement updated by crawler last time.
    /// </summary>
    public DateTime CrawledAt { get; set; }
    
    /// <summary>
    /// Date when advertisement was inserted into the service database first time.
    /// </summary>
    public DateTime FirstTimeCrawledAt { get; set; }
    
    /// <summary>
    /// When the prediction process is finished.
    /// </summary>
    public DateTime? PredictedAt { get; set; }
    
    /// <summary>
    /// When the item is ready to get via API.
    /// </summary>
    public DateTime? ReadyAt { get; set; }
    
    /// <summary>
    /// When the advertisement was marked as deleted.
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    public decimal? RenovationRating { get; set; }

    public RatingConfidence RatingConfidence { get; set; }

    /// <summary>
    /// The flat was finished by a custom design project.
    /// </summary>
    public bool IsDesign { get; set; }

    /// <summary>
    /// Facts the description states, set together with <see cref="TextAnalyzedAt"/>.
    /// </summary>
    public DescriptionTags TextTags { get; set; }

    /// <summary>
    /// When the description was tagged, null until then and after the description changes.
    /// </summary>
    public DateTime? TextAnalyzedAt { get; set; }

    /// <summary>
    /// The version of the text model that set <see cref="TextTags"/>.
    /// </summary>
    public int? TextModelVersion { get; set; }

    /// <summary>
    /// How good the flat is for its price, from 0 to 1: half the renovation grade, half how far the price is below
    /// the price of similar flats. Null for a flat that is not ranked: no grade, a risky description tag, or too few
    /// flats to compare with. Set by the worker, together with the other Value fields.
    /// </summary>
    public decimal? ValueScore { get; set; }

    /// <summary>
    /// The share of the flats in <see cref="ValueArea"/>, this one included, that have a lower score, from 0 to 1.
    /// Null when the district has too few scored flats to rank among.
    /// </summary>
    public decimal? ValuePercentile { get; set; }

    /// <summary>
    /// The number of ranked flats in <see cref="ValueArea"/>, this flat included.
    /// </summary>
    public int? ValuePoolSize { get; set; }

    /// <summary>
    /// The subdistrict, or the district when the subdistrict has too few ranked flats, that the flat is ranked in.
    /// </summary>
    [MaxLength(200)]
    public string? ValueArea { get; set; }

    /// <summary>
    /// The main advertisement of the same flat. Null for the main one itself and for a flat that is advertised once.
    /// Set by the worker.
    /// </summary>
    public long? DuplicateOfId { get; set; }

    /// <summary>
    /// The risky tags of all the advertisements of the flat, saved with each of them: what one seller says about
    /// the flat is true for the others too. None for a flat that is advertised once. Set by the worker.
    /// </summary>
    public DescriptionTags FlatRiskTags { get; set; }

    public FlatType? FlatType { get; set; }
    
    public long? HouseId { get; set; }
    public House? House { get; set; }

    public ICollection<AdvertisementTransportStop> TransportStops { get; init; } = new List<AdvertisementTransportStop>();
    
    public ICollection<AdvertisementImage> LinkedImages { get; init; } = new List<AdvertisementImage>();
}