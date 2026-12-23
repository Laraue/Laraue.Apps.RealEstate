using Laraue.Core.DataAccess.Contracts;

namespace Laraue.Apps.RealEstate.Contracts;

public sealed record AdvertisementsRequest : IPaginatedRequest
{
    public Filter Filter { get; init; } = new();
    public PaginationData Pagination { get; init; } = new();
}

public class Filter
{
    public DateTime? MinDate { get; init; }
    
    public DateTime? MaxDate { get; init; }
    
    public decimal? MinPrice { get; init; }
    
    public decimal? MaxPrice { get; init; }

    public int? MinRenovationRating { get; init; }
    
    public int? MaxRenovationRating { get; init; }
    
    public decimal? MinPerSquareMeterPrice { get; init; }
    
    public decimal? MaxPerSquareMeterPrice { get; init; }

    public decimal? MinSquare { get; init; }
    
    public long? CityId { get; init; }

    public bool ExcludeFirstFloor { get; init; }
    
    public bool ExcludeLastFloor { get; init; }

    public byte? MinMetroStationPriority { get; init; }
    
    public AdvertisementsSort SortBy { get; init; }
    
    public SortOrder SortOrderBy { get; init; }
    
    public IList<long>? MetroIds { get; init; }
    
    public IList<int>? RoomsCount { get; init; }

    public int? DistanceInMinutes { get; init; }
    
    public AdvertisementSource? Source { get; init; }
    public string? SearchString { get; init; }

    /// <summary>
    /// Only flats whose description is tagged and that have none of <see cref="DescriptionTagExtensions.Risky"/> in any
    /// of their advertisements.
    /// </summary>
    public bool Trusted { get; init; }

    /// <summary>
    /// Only flats that have all of these tags.
    /// </summary>
    public DescriptionTags Tags { get; init; }

    /// <summary>
    /// Districts or subdistricts, a flat in any of them matches.
    /// </summary>
    public IList<string>? Areas { get; init; }
}