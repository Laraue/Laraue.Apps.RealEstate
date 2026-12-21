namespace Laraue.Apps.RealEstate.Contracts;

public static class DescriptionTagExtensions
{
    /// <summary>
    /// The tags that tell a buyer to look closer before trusting the price or the flat itself: it is not built,
    /// the price is paid in parts, extras cost on top of the listed price, or a tenant lives there.
    /// "Trusted" searches leave out flats that have any of them.
    /// </summary>
    public const DescriptionTags Risky = DescriptionTags.NotBuiltYet
        | DescriptionTags.InstallmentPlan
        | DescriptionTags.ExtrasPricedSeparately
        | DescriptionTags.RentedOut;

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
