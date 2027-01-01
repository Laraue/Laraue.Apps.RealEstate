using Laraue.Apps.RealEstate.ApiHost.Requests;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Core.DataAccess.Contracts;
using Microsoft.AspNetCore.Mvc;
using Filter = Laraue.Apps.RealEstate.Contracts.Filter;

namespace Laraue.Apps.RealEstate.ApiHost.Controllers;

[Route("/api/advertisements")]
[ApiController]
public sealed class AdvertisementsController : ControllerBase
{
   private readonly IAdvertisementService _service;
   private readonly IAdvertisementStatsService _statsService;

   public AdvertisementsController(IAdvertisementService service, IAdvertisementStatsService statsService)
   {
      _service = service;
      _statsService = statsService;
   }

   [HttpPost("list")]
   public Task<IShortPaginatedResult<AdvertisementDto>> GetAdvertisementsAsync([FromBody] GetAdvertisementsRequest request)
   {
      return _service.GetAdvertisementsAsync(
         new AdvertisementsRequest
         {
            Filter = new Filter
            {
               MaxDate = request.Filter.MaxDate.ToUtc(),
               MinDate = request.Filter.MinDate.ToUtc(),
               MetroIds = request.Filter.MetroIds,
               MaxPrice = request.Filter.MaxPrice,
               MinPrice = request.Filter.MinPrice,
               ExcludeFirstFloor = request.Filter.ExcludeFirstFloor,
               ExcludeLastFloor = request.Filter.ExcludeLastFloor,
               MaxRenovationRating = request.Filter.MaxRenovationRating,
               MinRenovationRating = request.Filter.MinRenovationRating,
               MaxPerSquareMeterPrice = request.Filter.MaxPerSquareMeterPrice,
               MinPerSquareMeterPrice = request.Filter.MinPerSquareMeterPrice,
               MinMetroStationPriority = request.Filter.MinMetroStationPriority,
               SortOrderBy = request.Filter.SortOrder,
               SortBy = request.Filter.SortBy,
               MinSquare = request.Filter.MinSquare,
               RoomsCount = request.Filter.RoomsCount,
               Source = request.Filter.Source,
               SearchString = request.Filter.SearchString,
               Areas = request.Filter.Areas,
               CityId = request.Filter.CityId,
               Trusted = request.Filter.Trusted,
               Tags = DescriptionTagExtensions.TryParse(request.Filter.Tags ?? [], out var tags) ? tags : DescriptionTags.None,
            },
            Pagination = new PaginationData
            {
               Page = request.Pagination.Page,
               PerPage = request.Pagination.PerPage,
            }
         });
   }

   [HttpGet("areas")]
   public Task<IList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken)
   {
      return _service.GetAreasAsync(cancellationToken);
   }

   [HttpGet("stats")]
   public Task<AdvertisementStatsDto> GetStatsAsync(CancellationToken cancellationToken)
   {
      return _statsService.GetStatsAsync(cancellationToken);
   }

   [HttpGet("chart")]
   public Task<IList<MainChartDayItemDto>> GetMainChartAsync(GetMainChartRequest request)
   {
      return _service.GetMainChartAsync(
         new RangeChartRequest
         {
            MaxDate = request.MaxDate.ToUtc(),
            MinDate = request.MinDate.ToUtc()
         });
   }

   [HttpGet("sitemap")]
   public Task<IList<AdvertisementSitemapItemDto>> GetSitemapAsync(CancellationToken cancellationToken)
   {
      return _service.GetSitemapAsync(cancellationToken);
   }

   /// <summary>
   /// 200 with the flat, 410 for a flat that was removed, 204 for an id that is not shown.
   /// </summary>
   [HttpGet("{id:long}")]
   public async Task<ActionResult<AdvertisementDto>> GetAdvertisementByIdAsync(
      [FromRoute] long id,
      CancellationToken cancellationToken)
   {
      var lookup = await _service.FindAdvertisementAsync(id, cancellationToken);

      return lookup switch
      {
         { Status: AdvertisementLookupStatus.Found, Advertisement: { } advertisement } => advertisement,
         { Status: AdvertisementLookupStatus.Gone } => StatusCode(StatusCodes.Status410Gone),
         _ => NoContent(),
      };
   }
}
