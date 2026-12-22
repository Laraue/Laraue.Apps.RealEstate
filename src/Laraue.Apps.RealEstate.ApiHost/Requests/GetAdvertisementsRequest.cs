using System.ComponentModel.DataAnnotations;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Core.DataAccess.Contracts;

namespace Laraue.Apps.RealEstate.ApiHost.Requests;

public sealed record GetAdvertisementsRequest : IPaginatedRequest, IValidatableObject
{
    /// <summary>
    /// The most flats a client may ask for at once (the frontend asks for 21).
    /// </summary>
    public const int MaxPerPage = 100;

    public Filter Filter { get; init; } = new();
    public PaginationData Pagination { get; init; } = new();

    /// <summary>
    /// The pagination library throws for a page size below 1, which would answer 500 and log an
    /// unhandled exception: a wrong request is the client's error, so it answers 400 with the reason.
    /// </summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Pagination.PerPage is < 1 or > MaxPerPage)
        {
            yield return new ValidationResult(
                $"Per page should be between 1 and {MaxPerPage}",
                [$"{nameof(Pagination)}.{nameof(PaginationData.PerPage)}"]);
        }

        if (Filter.Tags is not null && !DescriptionTagExtensions.TryParse(Filter.Tags, out _))
        {
            yield return new ValidationResult(
                "Tags should be names of description tags",
                [$"{nameof(Filter)}.{nameof(Filter.Tags)}"]);
        }

        if (Pagination.Page < 0)
        {
            yield return new ValidationResult(
                "Page should be 0 or greater",
                [$"{nameof(Pagination)}.{nameof(PaginationData.Page)}"]);
        }
    }
}

public class Filter
{
    public DateTime? MinDate { get; init; }
    
    public DateTime? MaxDate { get; init; }
    
    [Range(0, 100_000_000_000)]
    public decimal? MinPrice { get; init; }
    
    [Range(0, 100_000_000_000)]
    public decimal? MaxPrice { get; init; }

    [Range(0, 10)]
    public int? MinRenovationRating { get; init; }
    
    [Range(0, 10)]
    public int? MaxRenovationRating { get; init; }
    
    [Range(0, 10_000_000)]
    public decimal? MinPerSquareMeterPrice { get; init; }
    
    [Range(0, 10_000_000)]
    public decimal? MaxPerSquareMeterPrice { get; init; }
    
    [Range(0, 30000)]
    public decimal? MinSquare { get; init; }

    public bool ExcludeFirstFloor { get; init; }
    
    public bool ExcludeLastFloor { get; init; }
    
    public long? CityId { get; init; }
    
    public byte? MinMetroStationPriority { get; init; }

    public AdvertisementsSort SortBy { get; init; }
    
    public SortOrder SortOrder { get; init; }

    public IList<long>? MetroIds { get; init; }
    
    public IList<int>? RoomsCount { get; init; }
    
    public AdvertisementSource? Source { get; init; }
    
    public string? SearchString { get; init; }

    public IList<string>? Areas { get; init; }

    /// <summary>
    /// Leave out the flats whose description is not tagged yet or says something risky: not built, installments,
    /// extras priced separately, rented out, not a flat, a listed area that is not all living space.
    /// </summary>
    public bool Trusted { get; init; }

    /// <summary>
    /// Only flats that have all of these tags, by name: <c>owner_direct</c>.
    /// </summary>
    public IList<string>? Tags { get; init; }
}
