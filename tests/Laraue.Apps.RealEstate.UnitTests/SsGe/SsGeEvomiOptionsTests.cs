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
    public void CreateProxy_ShouldUseCoreHttpsGatewayAndCountry_WhenEvomiIsEnabled()
    {
        var options = new SsGeEvomiOptions
        {
            Enabled = true,
            Username = "sample-user",
            Password = "sample-password",
            Country = "ge",
        };

        var proxy = Assert.IsType<WebProxy>(options.CreateProxy());
        var target = new Uri("https://home.ss.ge/");
        Assert.False(proxy.IsBypassed(target));
        Assert.Equal(new Uri("https://core-residential.evomi-proxy.com:1001"), proxy.GetProxy(target));
        var credentials = Assert.IsType<NetworkCredential>(proxy.Credentials);
        Assert.Equal("sample-user", credentials.UserName);
        Assert.Equal("sample-password_country-GE", credentials.Password);
    }

    [Theory]
    [InlineData(null, "password", "GE")]
    [InlineData("username", " ", "GE")]
    [InlineData("username", "password", "Georgia")]
    [InlineData("username", "password", "G1")]
    public void CreateProxy_ShouldRejectInvalidSettings_WhenEvomiIsEnabled(
        string? username, string password, string country)
    {
        var options = new SsGeEvomiOptions
        {
            Enabled = true,
            Username = username,
            Password = password,
            Country = country,
        };

        Assert.Throws<InvalidOperationException>(() => options.CreateProxy());
    }
}
