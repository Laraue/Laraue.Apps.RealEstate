using System.Net;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

/// <summary>
/// Settings of the Evomi Core Residential proxy used for ss.ge requests. Evomi bills by traffic,
/// so the size of an answer is limited too.
/// </summary>
public sealed class SsGeEvomiOptions
{
    /// <summary>
    /// The default of <see cref="MaxResponseBytes"/>: a page takes about 50 KB of traffic, 200 KB means something is wrong.
    /// </summary>
    public const long DefaultMaxResponseBytes = 200 * 1024;

    /// <summary>
    /// Route requests through the proxy. Nothing else here is checked while it is off.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// The HTTPS address of the gateway, without a path, a query or user info.
    /// </summary>
    public string? Endpoint { get; init; }

    /// <summary>
    /// The user name of the Evomi proxy account.
    /// </summary>
    public string? Username { get; init; }

    /// <summary>
    /// The base proxy password; the country is appended to it when the proxy is created.
    /// </summary>
    public string? Password { get; init; }

    /// <summary>
    /// A two-letter country code, the exit nodes are chosen in it.
    /// </summary>
    public string? Country { get; init; }

    /// <summary>
    /// The most traffic one request may take from the proxy, counted on the wire: compressed, with headers.
    /// The page is decoded to several times more, which is not counted. A request over the limit is dropped
    /// while it is read, so a changed or broken page can't burn the paid traffic.
    /// </summary>
    public long MaxResponseBytes { get; init; } = DefaultMaxResponseBytes;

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
            && Country.All(char.IsAsciiLetter)
            && MaxResponseBytes > 0);
    }

    /// <summary>
    /// Creates the proxy, or null when it is turned off.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings are not valid.</exception>
    public WebProxy? CreateProxy()
    {
        if (!Enabled)
        {
            return null;
        }

        if (!IsValid())
        {
            throw new InvalidOperationException(
                "Evomi requires an HTTPS endpoint, proxy username, password, two-letter country and a positive response size limit.");
        }

        return new WebProxy(Endpoint!)
        {
            Credentials = new NetworkCredential(Username, $"{Password}_country-{Country!.ToUpperInvariant()}"),
        };
    }
}
