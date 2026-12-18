using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.Contracts;

namespace Laraue.Apps.RealEstate.Crawling.AppServices.TbilisiRent;

/// <summary>
/// Reads the sitemap and the JSON that tbilisi-rent.ge puts into its flat pages.
/// Seller and contact fields are never read.
/// </summary>
public static partial class TbilisiRentPageParser
{
    private const string LinkPrefix = "/details?id=";
    private const string ImagePrefix = "https://tbilisi-rent.ge/uploads/";
    private const string NotSpecified = "Не указано";

    /// <summary>
    /// Identifiers of the flat pages listed in the sitemap.
    /// </summary>
    public static long[] ParseSitemap(string xml)
    {
        return SitemapLink().Matches(xml)
            .Select(match => long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .Distinct()
            .Order()
            .ToArray();
    }

    public static string GetLink(long id) => LinkPrefix + id.ToString(CultureInfo.InvariantCulture);

    public static TbilisiRentPage ParseDetail(string html)
    {
        var match = DataScript().Match(html);
        if (!match.Success)
        {
            throw new FormatException("The page has no preload-data block");
        }

        using var document = JsonDocument.Parse(match.Groups[1].Value);
        var root = document.RootElement;

        if (!string.Equals(Text(root, "deal"), "sale", StringComparison.Ordinal))
        {
            return new TbilisiRentPage { IsSale = false };
        }

        if (!root.TryGetProperty("listing", out var flat) || flat.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("The page has no listing");
        }

        var id = Text(flat, "id") ?? throw new FormatException("The listing has no id");
        var price = Number(flat, "price");
        var square = Number(flat, "space");
        var published = Number(flat, "date_created") is { } seconds
            ? DateTimeOffset.FromUnixTimeSeconds((long)seconds).UtcDateTime
            : (DateTime?)null;

        if (Number(flat, "status") != 1 || price is not > 0 || square is not > 0 || published is null)
        {
            return new TbilisiRentPage { IsSale = true };
        }

        return new TbilisiRentPage
        {
            IsSale = true,
            Advertisement = new Advertisement
            {
                Id = id,
                Link = LinkPrefix + id,
                // the page has no currency, prices are in dollars
                TotalPrice = price.Value,
                ListedPrice = price.Value,
                Currency = Currency.Usd,
                RoomsCount = (int)(Number(flat, "total_rooms") ?? 0),
                Square = square.Value,
                FloorNumber = (int)(Number(flat, "floor") ?? 0),
                TotalFloorsNumber = (int)(Number(flat, "total_floors") ?? 0),
                ShortDescription = ReadDescription(flat),
                // the page shows no change date
                UpdatedAt = published.Value,
                PublishedAt = published,
                ImageLinks = ReadImages(flat),
                FlatType = FlatType.Flat,
                TransportStops = ReadStops(flat),
                District = Text(flat, "district"),
                Street = Text(flat, "address"),
                Latitude = (double?)Number(flat, "latitude"),
                Longitude = (double?)Number(flat, "longitude"),
                Condition = Specified(flat, "condition"),
                BuildingStatus = Specified(flat, "building"),
            },
        };
    }

    private static string? ReadDescription(JsonElement flat)
    {
        var text = Text(flat, "description") ?? Text(flat, "description_en");

        // sellers write their phones into the text
        return text is null
            ? null
            : PhoneLike().Replace(text, match => match.Value.Count(char.IsDigit) >= 9 ? "[phone]" : match.Value);
    }

    private static string[] ReadImages(JsonElement flat)
    {
        return flat.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray()
                .Where(image => image.ValueKind == JsonValueKind.String)
                .Select(image => image.GetString())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => ImagePrefix + Uri.EscapeDataString(name!))
                .ToArray()
            : [];
    }

    private static TransportStop[] ReadStops(JsonElement flat)
    {
        return Text(flat, "subway") is { } name
            ? [new TransportStop
            {
                Name = name,
                Minutes = (int)(Number(flat, "subway_time") ?? 0),
                DistanceType = DistanceType.Foot,
            }]
            : [];
    }

    private static string? Specified(JsonElement element, string name)
    {
        var text = Text(element, name);

        return text == NotSpecified ? null : text;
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

    [GeneratedRegex("""<script id="preload-data" type="application/json">(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex DataScript();

    [GeneratedRegex(@"<loc>\s*https://tbilisi-rent\.ge/details\?id=(\d+)\s*</loc>")]
    private static partial Regex SitemapLink();

    [GeneratedRegex(@"\+?\d[\d \-()]{7,}\d")]
    private static partial Regex PhoneLike();
}
