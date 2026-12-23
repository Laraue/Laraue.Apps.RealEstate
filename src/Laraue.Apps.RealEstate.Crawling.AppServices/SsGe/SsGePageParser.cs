using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.Contracts;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

/// <summary>
/// Reads the JSON that home.ss.ge puts into its pages. Seller names and phones are never read.
/// </summary>
public static partial class SsGePageParser
{
    private const string LinkPrefix = "/en/real-estate/";

    /// <exception cref="SiteRefusedException">The site limited the requests and sent a page without the list.</exception>
    public static SsGeListItem[] ParseList(string html)
    {
        using var document = ReadData(html);

        var pageProps = document.RootElement.GetProperty("props").GetProperty("pageProps");
        if (!HasObject(pageProps, "applicationList"))
        {
            ThrowIfRateLimited(pageProps);
        }

        var items = pageProps
            .GetProperty("applicationList")
            .GetProperty("realStateItemModel");

        return items
            .EnumerateArray()
            .Select(item =>
            {
                var (currency, listedPrice, _) = ReadPrice(item);

                return new SsGeListItem
                {
                    Id = Text(item, "applicationId")!,
                    Link = LinkPrefix + Text(item, "detailUrl"),
                    ListedPrice = listedPrice,
                    Currency = currency,
                    Square = Number(item, "totalArea") ?? 0,
                    FloorNumber = (int)(Number(item, "floorNumber") ?? 0),
                    PublishedAt = Date(item, "createDate"),
                    OrderedAt = Date(item, "orderDate"),
                };
            })
            .ToArray();
    }

    /// <summary>
    /// Null when the flat can't be used: it is not active, or has no price or area.
    /// </summary>
    /// <exception cref="SiteRefusedException">The site limited the requests and sent a page without the flat.</exception>
    public static Advertisement? ParseDetail(string html, SsGeListItem item)
    {
        using var document = ReadData(html);

        var pageProps = document.RootElement.GetProperty("props").GetProperty("pageProps");
        if (!HasObject(pageProps, "applicationData"))
        {
            ThrowIfRateLimited(pageProps);
            return null;
        }

        var data = pageProps.GetProperty("applicationData");
        var inactive = data.TryGetProperty("isInactiveApplication", out var flag) && flag.ValueKind == JsonValueKind.True;
        var (_, _, usdPrice) = ReadPrice(data);

        // the crawler compares these with the list to see changes, so they are taken from the list
        if (inactive || item.ListedPrice is not > 0 || usdPrice is not > 0 || item.Square <= 0)
        {
            return null;
        }

        var address = data.GetProperty("address");

        return new Advertisement
        {
            Id = item.Id,
            Link = item.Link,
            TotalPrice = usdPrice.Value,
            ListedPrice = item.ListedPrice.Value,
            Currency = item.Currency,
            Square = item.Square,
            RoomsCount = (int)(Number(data, "rooms") ?? 0),
            FloorNumber = item.FloorNumber,
            TotalFloorsNumber = (int)(Number(data, "floors") ?? 0),
            ShortDescription = ReadDescription(data),
            UpdatedAt = Date(data, "orderDate") ?? throw new FormatException("The flat page has no date"),
            PublishedAt = item.PublishedAt,
            ImageLinks = ReadImages(data),
            FlatType = FlatType.Flat,
            TransportStops = ReadStops(data),
            District = Text(address, "districtTitle"),
            Subdistrict = Text(address, "subdistrictTitle"),
            Street = Text(address, "streetTitle"),
            // the site shows "0" when the seller gave no number
            HouseNumber = Text(address, "streetNumber") is var number && number != "0" ? number : null,
            Latitude = (double?)Number(data, "locationLatitude"),
            Longitude = (double?)Number(data, "locationLongitude"),
            Condition = Text(data, "state"),
            BuildingStatus = Text(data, "realEstateStatus"),
        };
    }

    private static JsonDocument ReadData(string html)
    {
        var match = DataScript().Match(html);

        return match.Success
            ? JsonDocument.Parse(match.Groups[1].Value)
            : throw new FormatException("The page has no __NEXT_DATA__ block");
    }

    private static bool HasObject(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object;
    }

    /// <summary>
    /// Over the request limit the site still answers 200, with a page that has this flag instead of the data.
    /// </summary>
    private static void ThrowIfRateLimited(JsonElement pageProps)
    {
        if (pageProps.TryGetProperty("rateLimited", out var flag) && flag.ValueKind == JsonValueKind.True)
        {
            throw new SiteRefusedException("The site answered that the requests are rate limited");
        }
    }

    private static (Currency Currency, decimal? Listed, decimal? Usd) ReadPrice(JsonElement flat)
    {
        var price = flat.GetProperty("price");

        // 1 is lari, 2 is dollars
        var currency = Number(price, "currencyType") == 1 ? Currency.Gel : Currency.Usd;
        var usd = Number(price, "priceUsd");

        return (currency, currency == Currency.Gel ? Number(price, "priceGeo") : usd, usd);
    }

    private static string? ReadDescription(JsonElement data)
    {
        if (!data.TryGetProperty("description", out var description) || description.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // a language may hold only empty HTML, then the next one is taken
        var text = HtmlText.ToPlain(Text(description, "ru")) ?? HtmlText.ToPlain(Text(description, "en"))
            ?? HtmlText.ToPlain(Text(description, "text")) ?? HtmlText.ToPlain(Text(description, "ka"));

        // sellers write their phones into the text, with the tags gone a phone is in one piece
        return text is null
            ? null
            : PhoneLike().Replace(text, match => match.Value.Count(char.IsDigit) >= 9 ? "[phone]" : match.Value);
    }

    private static string[] ReadImages(JsonElement data)
    {
        return data.TryGetProperty("appImages", out var images) && images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray()
                .OrderBy(image => Number(image, "orderNo"))
                .Select(image => Text(image, "fileName"))
                .OfType<string>()
                .ToArray()
            : [];
    }

    private static TransportStop[] ReadStops(JsonElement data)
    {
        if (!data.TryGetProperty("nearbySubwayStations", out var stations) || stations.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return stations
            .EnumerateArray()
            .Where(station => Text(station, "stationTitle") is not null)
            .Select(station => new TransportStop
            {
                // "tavisuplebis_moedani" -> "Tavisuplebis Moedani"
                Name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                    Text(station, "stationTitle")!.Replace('_', ' ')),
                Minutes = (int)(Number(station, "timeDistance") ?? 0),
                DistanceType = DistanceType.Foot,
            })
            .DistinctBy(stop => stop.Name)
            .ToArray();
    }

    private static string? Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };

        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static decimal? Number(JsonElement element, string name)
    {
        return decimal.TryParse(Text(element, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static DateTime? Date(JsonElement element, string name)
    {
        return DateTimeOffset.TryParse(
            Text(element, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date.UtcDateTime
            : null;
    }

    [GeneratedRegex("""<script id="__NEXT_DATA__"[^>]*>(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex DataScript();

    [GeneratedRegex(@"\+?\d[\d \-()]{7,}\d")]
    private static partial Regex PhoneLike();
}
