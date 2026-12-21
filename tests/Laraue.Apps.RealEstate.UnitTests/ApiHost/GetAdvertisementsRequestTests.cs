using System.ComponentModel.DataAnnotations;
using Laraue.Apps.RealEstate.ApiHost.Requests;
using Laraue.Core.DataAccess.Contracts;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ApiHost;

public sealed class GetAdvertisementsRequestTests
{
    private static List<ValidationResult> Validate(GetAdvertisementsRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(21, 0)]
    [InlineData(GetAdvertisementsRequest.MaxPerPage, 5)]
    public void Validate_AcceptsAUsablePage(int perPage, int page)
    {
        var request = new GetAdvertisementsRequest { Pagination = new PaginationData { Page = page, PerPage = perPage } };

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(GetAdvertisementsRequest.MaxPerPage + 1)]
    public void Validate_RejectsAPageSizeOutOfRange(int perPage)
    {
        var request = new GetAdvertisementsRequest { Pagination = new PaginationData { PerPage = perPage } };

        var error = Assert.Single(Validate(request));
        Assert.Contains("Per page", error.ErrorMessage);
        Assert.Contains("Pagination.PerPage", error.MemberNames);
    }

    [Fact]
    public void Validate_RejectsARequestWithoutPagination()
    {
        // what a body without a "pagination" object becomes: the default page size is below 1
        var request = new GetAdvertisementsRequest();

        Assert.Contains(Validate(request), error => error.ErrorMessage!.Contains("Per page"));
    }

    [Fact]
    public void Validate_RejectsANegativePage()
    {
        var request = new GetAdvertisementsRequest { Pagination = new PaginationData { Page = -1, PerPage = 10 } };

        var error = Assert.Single(Validate(request));
        Assert.Contains("Page", error.ErrorMessage);
    }

    [Fact]
    public void Validate_AcceptsTagNames()
    {
        var request = new GetAdvertisementsRequest { Filter = new Filter { Tags = ["owner_direct", "rented_out"] }, Pagination = new PaginationData { PerPage = 21 } };

        Assert.Empty(Validate(request));
    }

    [Fact]
    public void Validate_RejectsAnUnknownTag()
    {
        var request = new GetAdvertisementsRequest { Filter = new Filter { Tags = ["owner_direct", "cheap"] }, Pagination = new PaginationData { PerPage = 21 } };

        var error = Assert.Single(Validate(request));
        Assert.Contains("Filter.Tags", error.MemberNames);
    }
}
