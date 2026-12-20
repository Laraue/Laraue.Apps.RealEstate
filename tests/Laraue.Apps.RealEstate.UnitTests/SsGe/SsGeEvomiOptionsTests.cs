using System.Net;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

namespace Laraue.Apps.RealEstate.UnitTests.SsGe;

public class SsGeEvomiOptionsTests
{
    [Fact]
    public void CreateProxy_ShouldReturnNull_WhenEvomiIsDisabled()
    {
        var options = new SsGeEvomiOptions();

        Assert.Null(options.CreateProxy());
    }

    [Fact]
    public void CreateProxy_ShouldUseConfiguredHttpsGatewayAndCountry_WhenEvomiIsEnabled()
    {
        var options = new SsGeEvomiOptions
        {
            Enabled = true,
            Endpoint = "https://sample-proxy.example:8443",
            Username = "sample-user",
            Password = "sample-password",
            Country = "ge",
        };

        var proxy = Assert.IsType<WebProxy>(options.CreateProxy());
        var target = new Uri("https://home.ss.ge/");
        Assert.False(proxy.IsBypassed(target));
        Assert.Equal(new Uri("https://sample-proxy.example:8443"), proxy.GetProxy(target));
        var credentials = Assert.IsType<NetworkCredential>(proxy.Credentials);
        Assert.Equal("sample-user", credentials.UserName);
        Assert.Equal("sample-password_country-GE", credentials.Password);
    }

    [Fact]
    public void IsValid_ShouldBeTrue_WhenEvomiIsDisabledWithEmptySettings()
    {
        Assert.True(new SsGeEvomiOptions { Enabled = false }.IsValid());
    }

    [Fact]
    public void MaxResponseBytes_ShouldBe200Kilobytes_ByDefault()
    {
        Assert.Equal(204_800, new SsGeEvomiOptions().MaxResponseBytes);
    }

    [Theory]
    [InlineData("https://user:secret@proxy.example")]
    [InlineData("https://proxy.example/path")]
    [InlineData("https://proxy.example#fragment")]
    [InlineData("proxy.example")]
    public void IsValid_ShouldBeFalse_WhenEndpointIsNotAPlainHttpsAddress(string endpoint)
    {
        var options = Enabled(endpoint: endpoint);

        Assert.False(options.IsValid());
    }

    [Fact]
    public void IsValid_ShouldBeFalse_WhenCountryIsMissing()
    {
        Assert.False(Enabled(country: null).IsValid());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void IsValid_ShouldBeFalse_WhenResponseLimitIsNotPositive(long limit)
    {
        Assert.False(Enabled(maxResponseBytes: limit).IsValid());
    }

    private static SsGeEvomiOptions Enabled(
        string? endpoint = "https://proxy.example",
        string? country = "GE",
        long maxResponseBytes = 1000) => new()
    {
        Enabled = true,
        Endpoint = endpoint,
        Username = "username",
        Password = "password",
        Country = country,
        MaxResponseBytes = maxResponseBytes,
    };

    [Theory]
    [InlineData(null, "username", "password", "GE")]
    [InlineData("http://proxy.example", "username", "password", "GE")]
    [InlineData("https://proxy.example/?option=1", "username", "password", "GE")]
    [InlineData("https://proxy.example", null, "password", "GE")]
    [InlineData("https://proxy.example", "username", " ", "GE")]
    [InlineData("https://proxy.example", "username", "password", "Georgia")]
    [InlineData("https://proxy.example", "username", "password", "G1")]
    public void CreateProxy_ShouldRejectInvalidSettings_WhenEvomiIsEnabled(
        string? endpoint, string? username, string password, string country)
    {
        var options = new SsGeEvomiOptions
        {
            Enabled = true,
            Endpoint = endpoint,
            Username = username,
            Password = password,
            Country = country,
        };

        Assert.Throws<InvalidOperationException>(() => options.CreateProxy());
    }
}
