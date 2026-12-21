using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Laraue.Apps.RealEstate.ApiHost;

public static class ApiJsonExtensions
{
    /// <summary>
    /// Reads and writes numbers only as JSON numbers. By default a number may also arrive as a string, and then the
    /// OpenAPI document describes every integer as "number | string": the frontend's generated types become unusable.
    /// </summary>
    public static IMvcBuilder AddStrictJsonNumbers(this IMvcBuilder builder)
    {
        builder.AddJsonOptions(options => options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        return builder;
    }
}
