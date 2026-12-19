using System.Net;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

public sealed class SsGeEvomiOptions
{
    public bool Enabled { get; init; }

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string? Country { get; init; }

    public bool IsValid()
    {
        return !Enabled || (!string.IsNullOrWhiteSpace(Username)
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
            throw new InvalidOperationException("Evomi requires a proxy username, password and two-letter country.");
        }

        return new WebProxy("https://core-residential.evomi-proxy.com:1001")
        {
            Credentials = new NetworkCredential(Username, $"{Password}_country-{Country!.ToUpperInvariant()}"),
        };
    }
}
