using System.Text.Json;
using Laraue.Apps.RealEstate.ApiHost;
using Laraue.Apps.RealEstate.ApiHost.Requests;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.ApiHost;

public sealed class DateTimeExtensionsTests
{
    [Theory]
    [InlineData("2026-12-01", 0)]
    [InlineData("2026-12-01T10:00:00", 10)]
    [InlineData("2026-12-01T10:00:00Z", 10)]
    [InlineData("2026-12-01T10:00:00+04:00", 6)]
    public void ToUtc_ConvertsADateOfARequest(string sent, int expectedHour)
    {
        // read from JSON as the API does it: the kind of the date depends on how it was sent
        var request = JsonSerializer.Deserialize<GetMainChartRequest>(
            $$"""{"minDate":"{{sent}}"}""",
            JsonSerializerOptions.Web);

        var date = request!.MinDate.ToUtc();

        Assert.Equal(new DateTime(2026, 12, 01, expectedHour, 0, 0), date);
        Assert.Equal(DateTimeKind.Utc, date!.Value.Kind);
    }

    [Fact]
    public void ToUtc_KeepsAMissingDate()
    {
        Assert.Null(((DateTime?)null).ToUtc());
    }
}
