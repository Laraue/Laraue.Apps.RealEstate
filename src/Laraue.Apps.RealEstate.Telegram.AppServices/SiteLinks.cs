using System.Globalization;
using System.Text;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// Addresses of the site's pages. They repeat <c>layers/listings/shared/urls.ts</c> of laraue-apartments: the site
/// redirects a flat address that differs from its own and drops the query, and with it the mark of the bot.
/// </summary>
public static class SiteLinks
{
    private const string SiteUrl = "https://tbilisiflats.com";
    private const string Source = "utm_source=telegram";

    private static readonly Dictionary<char, string> Transliteration = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e", ['ж'] = "zh",
        ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['о'] = "o",
        ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u", ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts",
        ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sch", ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu",
        ['я'] = "ya",
    };

    public static string ForFlat(AdvertisementDto flat, BotLanguage language)
    {
        var parts = new List<string>
        {
            flat.Id.ToString(CultureInfo.InvariantCulture),
            flat.RoomsCount > 0 ? $"{flat.RoomsCount}-room-apartment" : "studio",
        };

        if (!string.IsNullOrEmpty(flat.District))
        {
            parts.Add(ToSlug(flat.District));
        }

        var square = Math.Round(flat.Square, MidpointRounding.AwayFromZero);
        parts.Add(string.Create(CultureInfo.InvariantCulture, $"{square:0}m2"));

        return $"{SiteUrl}{LanguagePath(language)}/flat/{string.Join('-', parts)}?{Source}";
    }

    public static string ForSearch(FlatSearch search, BotLanguage language)
    {
        var query = new StringBuilder();

        if (search.RoomsCount is not null)
        {
            query.Append(CultureInfo.InvariantCulture, $"rooms={search.RoomsCount}&");
        }

        // the site takes prices in thousands
        if (search.MinPrice is not null)
        {
            query.Append(CultureInfo.InvariantCulture, $"minPrice={search.MinPrice / 1000:0}&");
        }

        if (search.MaxPrice is not null)
        {
            query.Append(CultureInfo.InvariantCulture, $"maxPrice={search.MaxPrice / 1000:0}&");
        }

        // the list of flats is the home page: / in English, /ru and /ka in the other languages
        var path = language == BotLanguage.English ? "/" : LanguagePath(language);

        return $"{SiteUrl}{path}?{query}{Source}";
    }

    /// <summary>
    /// The district as the site shows it: the data holds Russian names, the other languages read them in Latin letters.
    /// </summary>
    public static string DistrictLabel(string district, BotLanguage language)
    {
        if (language == BotLanguage.Russian)
        {
            return district;
        }

        var words = ToSlug(district)
            .Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => char.ToUpperInvariant(x[0]) + x[1..]);

        return string.Join(' ', words);
    }

    private static string LanguagePath(BotLanguage language)
    {
        return language == BotLanguage.English ? string.Empty : $"/{language.ToCode()}";
    }

    private static string ToSlug(string text)
    {
        var slug = new StringBuilder();

        foreach (var letter in text.ToLowerInvariant())
        {
            var latin = Transliteration.GetValueOrDefault(letter, letter.ToString());

            foreach (var character in latin)
            {
                if (char.IsAsciiLetterOrDigit(character))
                {
                    slug.Append(character);
                }
                else if (slug.Length > 0 && slug[^1] != '-')
                {
                    slug.Append('-');
                }
            }
        }

        return slug.ToString().Trim('-');
    }
}
