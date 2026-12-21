using System.Reflection;
using System.Text.Json;
using Laraue.Apps.RealEstate.ApiHost;
using Laraue.Apps.RealEstate.ApiHost.Controllers;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Core.DataAccess.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using MvcJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace Laraue.Apps.RealEstate.UnitTests.ApiHost;

public sealed class ApiJsonExtensionsTests
{
    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddControllers().AddStrictJsonNumbers();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddStrictJsonNumbers_ReadsANumberGivenAsString_AsAnError()
    {
        using var provider = CreateProvider();
        var options = provider.GetRequiredService<IOptions<MvcJsonOptions>>().Value.JsonSerializerOptions;

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<PaginationData>("""{"page":"1","perPage":10}""", options));
    }

    [Fact]
    public void AddStrictJsonNumbers_ReadsANumber()
    {
        using var provider = CreateProvider();
        var options = provider.GetRequiredService<IOptions<MvcJsonOptions>>().Value.JsonSerializerOptions;

        var pagination = JsonSerializer.Deserialize<PaginationData>("""{"page":1,"perPage":10}""", options);

        Assert.Equal(10, pagination!.PerPage);
    }

    [Fact]
    public void AddStrictJsonNumbers_AppliesToMinimalEndpointsToo()
    {
        using var provider = CreateProvider();
        var options = provider.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions;

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<PaginationData>("""{"page":"1","perPage":10}""", options));
    }

    [Theory]
    [InlineData(typeof(AdvertisementsController))]
    [InlineData(typeof(MetroStationsController))]
    public void FrontendControllers_AreInTheOpenApiDocument(Type controller)
    {
        // An action outside [ApiController] is left out of /openapi/v1.json, so the generated frontend client
        // misses it. UtilsController is a maintenance endpoint the frontend does not call.
        Assert.NotNull(controller.GetCustomAttribute<ApiControllerAttribute>());
    }
}
