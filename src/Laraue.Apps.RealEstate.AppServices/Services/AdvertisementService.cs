using System.Linq.Expressions;
using Laraue.Apps.RealEstate.AppServices.Extensions;
using Laraue.Apps.RealEstate.AppServices.ValueScoring;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Contracts.Extensions;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DataAccess.Contracts;
using Laraue.Core.DataAccess.EFCore.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Laraue.Apps.RealEstate.AppServices.Services;

public sealed class AdvertisementService : IAdvertisementService
{
    private readonly AdvertisementsDbContext _dbContext;

    public AdvertisementService(AdvertisementsDbContext dbContext)
    {
        _dbContext = dbContext;
    }
    
    private static readonly Expression<Func<Advertisement, AdvertisementDto>> AdvertisementProjection =
        x => new AdvertisementDto
        {
            Id = x.Id,
            TotalFloorsNumber = x.TotalFloorsNumber,
            Link = x.SourceType.GetAdvertisementUrl(x.Link),
            FloorNumber = x.FloorNumber,
            TotalPrice = x.TotalPrice,
            SquareMeterPrice = Math.Round(x.SquareMeterPrice, 2),
            Square = Math.Round(x.Square, 1),
            RoomsCount = x.RoomsCount,
            SourceId = x.SourceId,
            SourceType = x.SourceType,
            SourceName = x.SourceType.GetDisplayName(),
            RenovationRating = x.RenovationRating,
            RatingConfidence = x.RatingConfidence,
            IsDesign = x.IsDesign,
            IsTextAnalyzed = x.TextAnalyzedAt != null,
            TextTags = x.TextTags | x.FlatRiskTags,
            ValuePercentile = x.ValuePercentile,
            ValuePoolSize = x.ValuePoolSize,
            ValueArea = x.ValueArea,
            DuplicateOfId = x.DuplicateOfId,
            ShortDescription = x.ShortDescription,
            MetroStations = x.TransportStops
                .Select(y => new AdvertisementMetroStationDto
                {
                    Name = y.TransportStop!.Name,
                    DistanceType = y.DistanceType,
                    DistanceInMinutes = y.DistanceInMinutes,
                    Color = y.TransportStop.Color,
                    Id = y.Id
                }),
            UpdatedAt = x.UpdatedAt,
            FirstTimeCrawledAt = x.FirstTimeCrawledAt,
            CrawledAt = x.CrawledAt,
            HouseNumber = x.House!.Number,
            CityName = x.City!.Name,
            District = x.District,
            Subdistrict = x.Subdistrict,
            PublishedAt = x.PublishedAt,
            Condition = x.Condition,
            BuildingStatus = x.BuildingStatus,
            HouseId = x.HouseId,
            Address = x.Street,
            Images = x.LinkedImages
                .Select(y => new AdvertisementImageDto
                {
                    Url = y.Image.Url,
                })
        };

    public Task<IShortPaginatedResult<AdvertisementDto>> GetAdvertisementsAsync(
        AdvertisementsRequest request,
        CancellationToken cancellationToken = default)
    {
        return GetAdvertisementsAsync(_dbContext.Advertisements.WhereMainAndShown(), request, cancellationToken);
    }

    public Task<IShortPaginatedResult<AdvertisementDto>> GetNewAdvertisementsAsync(
        AdvertisementsRequest request,
        Guid userId,
        DateTime foundAfter,
        CancellationToken cancellationToken = default)
    {
        // the main advertisement of a flat can change, so its other ones are checked too
        var query = _dbContext.Advertisements
            .WhereMainAndShown()
            .Where(x => x.FirstTimeCrawledAt > foundAfter)
            .Where(x => !_dbContext.Advertisements
                .Any(y => y.DuplicateOfId == x.Id && y.FirstTimeCrawledAt <= foundAfter))
            .Where(x => !_dbContext.SentFlats
                .Any(y => y.UserId == userId
                    && (y.AdvertisementId == x.Id || y.Advertisement!.DuplicateOfId == x.Id)));

        return GetAdvertisementsAsync(query, request, cancellationToken);
    }

    private async Task<IShortPaginatedResult<AdvertisementDto>> GetAdvertisementsAsync(
        IQueryable<Advertisement> query,
        AdvertisementsRequest request,
        CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        
        if (filter.MinDate is not null)
        {
            query = query.Where(x => x.UpdatedAt >= filter.MinDate);
        }
        
        if (filter.MaxDate is not null)
        {
            query = query.Where(x => x.UpdatedAt <= filter.MaxDate);
        }
        
        if (filter.ExcludeFirstFloor)
        {
            query = query.Where(x => x.FloorNumber != 1);
        }

        if (filter.ExcludeLastFloor)
        {
            query = query.Where(x => x.FloorNumber != x.TotalFloorsNumber);
        }

        if (filter.CityId is not null)
        {
            query = query.Where(x => x.CityId == filter.CityId);
        }

        if (filter.MinPrice is not null)
        {
            query = query.Where(x => x.TotalPrice >= filter.MinPrice);
        }
        
        if (filter.MaxPrice is not null)
        {
            query = query.Where(x => x.TotalPrice <= filter.MaxPrice);
        }
        
        if (filter.MaxRenovationRating is not null)
        {
            query = query.Where(x => x.RenovationRating <= filter.MaxRenovationRating);
        }
        
        if (filter.MinRenovationRating is not null)
        {
            query = query.Where(x => x.RenovationRating >= filter.MinRenovationRating);
        }
        
        if (filter.MetroIds?.Any() ?? false)
        {
            query = query
                .Where(adv => adv.TransportStops
                .Any(transportStop => filter.MetroIds
                    .Contains(transportStop.TransportStopId)));
        }
        
        if (filter.MinMetroStationPriority is not null)
        {
            query = query
                .Where(adv => adv.TransportStops
                .Any(transportStop =>
                    transportStop.TransportStop!.Priority
                    > filter.MinMetroStationPriority));
        }

        if (filter.DistanceInMinutes is not null)
        {
            query = query
                .Where(adv => adv.TransportStops
                    .Any(transportStop =>
                        transportStop.DistanceInMinutes
                        <= filter.DistanceInMinutes));
        }
        
        if (filter.MaxPerSquareMeterPrice is not null)
        {
            query = query.Where(x => x.SquareMeterPrice <= filter.MaxPerSquareMeterPrice);
        }
        
        if (filter.MinPerSquareMeterPrice is not null)
        {
            query = query.Where(x => x.SquareMeterPrice >= filter.MinPerSquareMeterPrice);
        }
        
        if (filter.MinSquare is not null)
        {
            query = query.Where(x => x.Square >= filter.MinSquare);
        }
        
        if (filter.RoomsCount?.Any() ?? false)
        {
            query = query.Where(x => filter.RoomsCount.Contains(x.RoomsCount));
        }

        if (filter.Source is not null)
        {
            query = query.Where(x => x.SourceType == filter.Source);
        }
        
        if (filter.Areas?.Any() ?? false)
        {
            query = query.Where(x => filter.Areas.Contains(x.District!) || filter.Areas.Contains(x.Subdistrict!));
        }

        if (filter.Trusted)
        {
            query = query.Where(x => x.TextAnalyzedAt != null && ((x.TextTags | x.FlatRiskTags) & DescriptionTagExtensions.Risky) == 0);
        }

        if (filter.Tags != DescriptionTags.None)
        {
            query = query.Where(x => ((x.TextTags | x.FlatRiskTags) & filter.Tags) == filter.Tags);
        }

        // each word has to be found in the address or in the description
        foreach (var word in (filter.SearchString ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pattern = $"%{word.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(x => EF.Functions.ILike(x.ShortDescription!, pattern)
                || EF.Functions.ILike(x.Street!, pattern)
                || EF.Functions.ILike(x.District!, pattern)
                || EF.Functions.ILike(x.Subdistrict!, pattern));
        }
        
        var orderedQuery = filter.SortBy switch
        {
            AdvertisementsSort.UpdatedAt => query.OrderBy(x => x.UpdatedAt, filter.SortOrderBy),
            AdvertisementsSort.SquareMeterPrice => query.OrderBy(x => x.SquareMeterPrice, filter.SortOrderBy),
            // flats without a grade go last in both directions
            AdvertisementsSort.RenovationRating => filter.SortOrderBy == SortOrder.Ascending
                ? query.OrderBy(x => x.RenovationRating == null).ThenBy(x => x.RenovationRating)
                : query.OrderBy(x => x.RenovationRating == null).ThenByDescending(x => x.RenovationRating),
            AdvertisementsSort.TotalPrice => query.OrderBy(x => x.TotalPrice, filter.SortOrderBy),
            AdvertisementsSort.Square => query.OrderBy(x => x.Square, filter.SortOrderBy),
            AdvertisementsSort.RoomsCount => query.OrderBy(x => x.RoomsCount, filter.SortOrderBy),
            // flats that are not ranked go last in both directions, the freshest first: before the first scores
            // are calculated this is the whole list
            AdvertisementsSort.BestValue => filter.SortOrderBy == SortOrder.Ascending
                ? query.OrderBy(x => x.ValueScore == null).ThenBy(x => x.ValueScore).ThenByDescending(x => x.UpdatedAt)
                : query.OrderBy(x => x.ValueScore == null).ThenByDescending(x => x.ValueScore).ThenByDescending(x => x.UpdatedAt),
            _ => throw new InvalidOperationException("Unknown SortBy"),
        };
        
        // split queries repeat the paging for each collection: without a unique order a tie could page differently
        orderedQuery = orderedQuery.ThenBy(x => x.UpdatedAt).ThenBy(x => x.Id);
        
        var result = await orderedQuery
            .Select(AdvertisementProjection)
            .ShortPaginateEFAsync(request.Pagination, cancellationToken);

        await EnrichMarketPrice(result.Data, cancellationToken);
        await CountOtherAdvertisementsAsync(result.Data, cancellationToken);
        
        return result;
    }
    
    public async Task<AdvertisementLookup> FindAdvertisementAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var advertisement = await _dbContext.Advertisements
            .AsNoTracking()
            .Where(x => x.Id == id && x.ReadyAt != null && x.DeletedAt == null)
            .Select(AdvertisementProjection)
            .SingleOrDefaultAsync(cancellationToken);

        if (advertisement is not null)
        {
            await EnrichMarketPrice([advertisement], cancellationToken);

            // the photos of one flat carry what the model saw on them, the list's photos do not
            var photos = await _dbContext.AdvertisementImages
                .AsNoTracking()
                .Where(x => x.AdvertisementId == id)
                .OrderBy(x => x.ImageId)
                .Select(x => new AdvertisementImageDto
                {
                    Url = x.Image.Url,
                    Type = x.Image.PhotoType,
                    Grade = x.Image.Grade,
                })
                .ToListAsync(cancellationToken);

            return new AdvertisementLookup(
                AdvertisementLookupStatus.Found,
                advertisement with
                {
                    Images = photos,
                    OtherAdvertisements = await GetOtherAdvertisementsAsync(advertisement, cancellationToken),
                });
        }

        var isRemoved = await _dbContext.Advertisements
            .AnyAsync(x => x.Id == id && x.ReadyAt != null && x.DeletedAt != null, cancellationToken);

        return new AdvertisementLookup(
            isRemoved ? AdvertisementLookupStatus.Gone : AdvertisementLookupStatus.NotFound,
            null);
    }

    public async Task<IList<AdvertisementSitemapItemDto>> GetSitemapAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Advertisements
            .AsNoTracking()
            .WhereMainAndShown()
            .OrderBy(x => x.Id)
            .Select(x => new AdvertisementSitemapItemDto(
                x.Id,
                x.RoomsCount,
                Math.Round(x.Square, 1),
                x.District,
                x.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken = default)
    {
        var areas = await _dbContext.Advertisements
            .WhereMainAndShown()
            .Where(x => x.District != null)
            .GroupBy(x => new { x.District, x.Subdistrict })
            .Select(x => new { x.Key.District, x.Key.Subdistrict, Count = x.Count() })
            .ToListAsync(cancellationToken);

        return areas
            .OrderBy(x => x.District)
            .ThenBy(x => x.Subdistrict)
            .Select(x => new AreaDto(x.District!, x.Subdistrict, x.Count))
            .ToList();
    }

    public async Task<IList<MainChartDayItemDto>> GetMainChartAsync(RangeChartRequest request)
    {
        var query = _dbContext
            .Advertisements
            .Where(x => x.UpdatedAt >= request.MinDate && x.UpdatedAt <= request.MaxDate);

        return await GetMainChartAsync(query);
    }

    public async Task<IList<MainChartDayItemDto>> GetMainChartAsync(IEnumerable<DateTime> dates)
    {
        dates = dates.Select(x => x.Date);
        
        var query = _dbContext
            .Advertisements
            .Where(x => dates.Contains(x.UpdatedAt.Date));

        return await GetMainChartAsync(query);
    }

    private async Task CountOtherAdvertisementsAsync(
        IList<AdvertisementDto> advertisements,
        CancellationToken cancellationToken)
    {
        var ids = advertisements.Select(x => (long?)x.Id).ToArray();
        var counts = await _dbContext.Advertisements
            .Where(x => ids.Contains(x.DuplicateOfId) && x.ReadyAt != null && x.DeletedAt == null)
            .GroupBy(x => x.DuplicateOfId!.Value)
            .Select(x => new { MainId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.MainId, x => x.Count, cancellationToken);

        foreach (var advertisement in advertisements)
        {
            advertisement.OtherAdvertisementsCount = counts.GetValueOrDefault(advertisement.Id);
        }
    }

    /// <summary>
    /// The other advertisements of the same flat, the main one first, then the cheapest.
    /// </summary>
    private async Task<IReadOnlyList<OtherAdvertisementDto>> GetOtherAdvertisementsAsync(
        AdvertisementDto advertisement,
        CancellationToken cancellationToken)
    {
        var mainId = advertisement.DuplicateOfId ?? advertisement.Id;

        return await _dbContext.Advertisements
            .Where(x => (x.Id == mainId || x.DuplicateOfId == mainId) && x.Id != advertisement.Id)
            .Where(x => x.ReadyAt != null && x.DeletedAt == null)
            .OrderBy(x => x.DuplicateOfId != null)
            .ThenBy(x => x.TotalPrice)
            .ThenBy(x => x.Id)
            .Select(x => new OtherAdvertisementDto
            {
                Id = x.Id,
                SourceName = x.SourceType.GetDisplayName(),
                Link = x.SourceType.GetAdvertisementUrl(x.Link),
                TotalPrice = x.TotalPrice,
                Square = Math.Round(x.Square, 1),
                RoomsCount = x.RoomsCount,
                District = x.District,
                UpdatedAt = x.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Compares each flat with the flats of the same area and finish, see <see cref="PeerSelector"/>.
    /// </summary>
    private async Task EnrichMarketPrice(IList<AdvertisementDto> advertisements, CancellationToken cancellationToken)
    {
        var districts = advertisements
            .Select(x => x.District)
            .OfType<string>()
            .Distinct()
            .ToArray();

        var flats = await _dbContext.Advertisements
            .WhereMainAndShown()
            .Where(x => ((x.TextTags | x.FlatRiskTags) & DescriptionTagExtensions.NotComparable) == 0)
            .Where(x => districts.Contains(x.District!))
            .Select(x => new ComparedFlat(
                x.Id, x.District, x.Subdistrict, x.Condition, x.RenovationRating, x.SquareMeterPrice, x.Square))
            .ToArrayAsync(cancellationToken);

        foreach (var advertisement in advertisements)
        {
            var flat = new ComparedFlat(
                advertisement.Id,
                advertisement.District,
                advertisement.Subdistrict,
                advertisement.Condition,
                advertisement.RenovationRating,
                advertisement.SquareMeterPrice,
                advertisement.Square);

            // the main advertisement of the same flat is not another flat of the market
            if (PeerSelector.Find(flat, flats.Where(x => x.Id != advertisement.DuplicateOfId)) is not { } peers)
            {
                continue;
            }

            advertisement.PredictedMarketPrice = Math.Round(
                peers.Flats.Select(x => x.SquareMeterPrice).Median() * advertisement.Square);
            advertisement.ComparedFlatsCount = peers.Flats.Count;
            advertisement.ComparedArea = peers.Area;
        }
    }

    private static Task<List<MainChartDayItemDto>> GetMainChartAsync(IQueryable<Advertisement> query)
    {
        return query.GroupBy(x => x.UpdatedAt.Date)
            .Select(x => new MainChartDayItemDto
            {
                Date = x.Key,
                Data = x.GroupBy(y => y.SourceType)
                    .Select(y => new MainChartItemDayItemDataDto
                    {
                        AdvertisementCount = y.Count(),
                        AveragePrice = (int)y.Average(z => z.TotalPrice),
                        AverageSquareMeterPrice = (int)y.Average(z => z.SquareMeterPrice),
                        SourceType = y.Key,
                    })
            })
            .OrderBy(x => x.Date)
            .ToListAsync();
    }
}