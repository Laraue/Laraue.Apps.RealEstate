using Laraue.Apps.RealEstate.ApiHost.Controllers;
using Laraue.Apps.RealEstate.ApiHost.Requests;
using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DataAccess.Contracts;
using Moq;
using Xunit;
using Xunit.Categories;
using Filter = Laraue.Apps.RealEstate.ApiHost.Requests.Filter;

namespace Laraue.Apps.RealEstate.IntegrationTests.ApiHost;

[IntegrationTest]
public sealed class AdvertisementsControllerTests : TestWithDatabase
{
    private readonly AdvertisementsController _controller;

    // what "2022-01-01" and "2022-01-02" of a request become
    private readonly DateTime _minDate = new(2022, 01, 01, 0, 0, 0, DateTimeKind.Unspecified);
    private readonly DateTime _maxDate = new(2022, 01, 02, 0, 0, 0, DateTimeKind.Unspecified);

    public AdvertisementsControllerTests()
    {
        _controller = new AdvertisementsController(
            new AdvertisementService(DbContext),
            Mock.Of<IAdvertisementStatsService>());

        foreach (var day in new[] { 1, 2 })
        {
            var updatedAt = new DateTime(2022, 01, day, 0, 0, 1, DateTimeKind.Utc);
            DbContext.Advertisements.Add(new Advertisement
            {
                UpdatedAt = updatedAt,
                ReadyAt = updatedAt,
                SourceId = day.ToString(),
                CityId = 1,
                Square = 40,
                TotalPrice = 100_000,
            });
        }

        DbContext.SaveChanges();
    }

    [Fact]
    public async Task Chart_AcceptsDatesWithoutATimeZoneAsync()
    {
        var days = await _controller.GetMainChartAsync(
            new GetMainChartRequest { MinDate = _minDate, MaxDate = _maxDate });

        Assert.Equal(_minDate, Assert.Single(days).Date);
    }

    [Fact]
    public async Task List_AcceptsDatesWithoutATimeZoneAsync()
    {
        var advertisements = await _controller.GetAdvertisementsAsync(
            new GetAdvertisementsRequest
            {
                Filter = new Filter { MinDate = _minDate, MaxDate = _maxDate },
                Pagination = new PaginationData { PerPage = 5 },
            });

        Assert.Equal("1", Assert.Single(advertisements.Data).SourceId);
    }
}
