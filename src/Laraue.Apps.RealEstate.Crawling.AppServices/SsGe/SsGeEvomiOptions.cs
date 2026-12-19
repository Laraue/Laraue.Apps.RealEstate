using System.Net;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

public sealed class SsGeEvomiOptions
{
    public bool Enabled { get; init; }

    public string? Endpoint { get; init; }

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string? Country { get; init; }

    public bool IsValid()
    {
        return !Enabled || (Uri.TryCreate(Endpoint, UriKind.Absolute, out var endpoint)
            && endpoint.Scheme == Uri.UriSchemeHttps
            && !string.IsNullOrEmpty(endpoint.Host)
            && string.IsNullOrEmpty(endpoint.UserInfo)
            && endpoint.PathAndQuery == "/"
            && string.IsNullOrEmpty(endpoint.Fragment)
            && !string.IsNullOrWhiteSpace(Username)
            && !string.IsNullOrWhiteSpace(Password)
            && Country is { Length: 2 }
            && Country.All(char.IsAsciiLetter));
    }

    public WebProxy? CreateProxy()
    {
        if (!Enabled)
        {
            return null;
        }

        if (!IsValid())
        {
            throw new InvalidOperationException("Evomi requires an HTTPS endpoint, proxy username, password and two-letter country.");
        }

        return new WebProxy(Endpoint!)
        {
            Credentials = new NetworkCredential(Username, $"{Password}_country-{Country!.ToUpperInvariant()}"),
        };
    }
}
