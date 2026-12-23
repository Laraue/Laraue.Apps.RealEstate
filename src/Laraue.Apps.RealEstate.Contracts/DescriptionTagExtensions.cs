namespace Laraue.Apps.RealEstate.Contracts;

public static class DescriptionTagExtensions
{
    /// <summary>
    /// The tags that tell a buyer to look closer before trusting the price or the flat itself: it is not built,
    /// the price is paid in parts, extras cost on top of the listed price, a tenant lives there, it is not a flat,
    /// a part of the listed area is not living space, or a developer advertises a project instead of one flat.
    /// "Trusted" searches leave out flats that have any of them.
    /// </summary>
    public const DescriptionTags Risky = DescriptionTags.NotBuiltYet
        | DescriptionTags.InstallmentPlan
        | DescriptionTags.ExtrasPricedSeparately
        | DescriptionTags.RentedOut
        | DescriptionTags.NotAFlat
        | DescriptionTags.AreaNotAllLiving
        | DescriptionTags.DeveloperListing;

    /// <summary>
    /// The tags of flats whose price per square meter says nothing about the price of other flats: a flat with a tenant is
    /// sold for its income, a shop or a garage has another market, a yard counted as living space makes the price per
    /// square meter look low, and a developer asks the price of an unfinished flat. Other flats are not compared with them.
    /// </summary>
    public const DescriptionTags NotComparable = DescriptionTags.RentedOut
        | DescriptionTags.NotAFlat
        | DescriptionTags.AreaNotAllLiving
        | DescriptionTags.DeveloperListing;

    /// <summary>
    /// The names of the tags set, as the model and the API call them: <c>not_built_yet</c>.
    /// </summary>
    public static IReadOnlyList<string> ToNames(this DescriptionTags tags)
    {
        return Enum.GetValues<DescriptionTags>()
            .Where(x => x != DescriptionTags.None && tags.HasFlag(x))
            .Select(ToName)
            .ToArray();
    }

    public static string ToName(this DescriptionTags tag)
    {
        return string.Concat(tag.ToString().Select((c, i) =>
            char.IsUpper(c) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(c) : c.ToString()));
    }

    /// <summary>
    /// False when a name is not a tag.
    /// </summary>
    public static bool TryParse(IEnumerable<string> names, out DescriptionTags tags)
    {
        tags = DescriptionTags.None;
        var known = Enum.GetValues<DescriptionTags>()
            .Where(x => x != DescriptionTags.None)
            .ToDictionary(ToName);

        foreach (var name in names)
        {
            if (!known.TryGetValue(name, out var tag))
            {
                return false;
            }

            tags |= tag;
        }

        return true;
    }

    private static readonly Dictionary<DescriptionTags, string> RussianNames = new()
    {
        [DescriptionTags.NotBuiltYet] = "ещё не построен",
        [DescriptionTags.InstallmentPlan] = "рассрочка",
        [DescriptionTags.ExtrasPricedSeparately] = "доп. места за отдельную цену",
        [DescriptionTags.UrgentSale] = "срочная продажа",
        [DescriptionTags.OwnerDirect] = "от собственника",
        [DescriptionTags.RentedOut] = "сдаётся жильцам",
        [DescriptionTags.FurnitureIncluded] = "с мебелью",
        [DescriptionTags.NotAFlat] = "не квартира",
        [DescriptionTags.AreaNotAllLiving] = "не вся площадь жилая",
        [DescriptionTags.NoFlatInfo] = "нет описания квартиры",
        [DescriptionTags.DeveloperListing] = "объявление застройщика",
    };

    /// <summary>
    /// Short names for the bot. A tag without a name here is shown by its own name.
    /// </summary>
    public static IReadOnlyList<string> ToRussianNames(this DescriptionTags tags)
    {
        return Enum.GetValues<DescriptionTags>()
            .Where(x => x != DescriptionTags.None && tags.HasFlag(x))
            .Select(x => RussianNames.TryGetValue(x, out var name) ? name : x.ToName())
            .ToArray();
    }
}
