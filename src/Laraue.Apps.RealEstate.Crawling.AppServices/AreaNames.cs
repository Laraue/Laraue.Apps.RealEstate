namespace Laraue.Apps.RealEstate.Crawling.AppServices;

/// <summary>
/// The district and subdistrict of a flat as the site stores them.
/// </summary>
public sealed record FlatArea(string? District, string? Subdistrict);

/// <summary>
/// tbilisi-rent.ge names areas in Russian and gives no subdistrict, while ss.ge names them in English with
/// both levels. This turns the Russian names into the English ones, so the same area is one area everywhere:
/// in the filter, in the search and in the comparison of similar flats.
/// </summary>
public static class AreaNames
{
    private const string DidubeChugureti = "Didube-Chugureti";
    private const string OldTbilisi = "Old Tbilisi";
    private const string VakeSaburtalo = "Vake-Saburtalo";
    private const string IsaniSamgori = "Isani-Samgori";
    private const string GldaniNadzaladevi = "Gldani-Nadzaladevi";

    // Names with no English counterpart in ss.ge data (Крцаниси, Нахаловка, За городом) stay as they are.
    private static readonly Dictionary<string, FlatArea> Russian = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Абанотубани"] = new(OldTbilisi, "Abanotubani"),
        ["Авлабари"] = new(OldTbilisi, "Avlabari"),
        ["Багеби"] = new(VakeSaburtalo, "Bagebi"),
        ["Ваке"] = new(VakeSaburtalo, "Vake"),
        ["Варкетили"] = new(IsaniSamgori, "Varketili"),
        ["Вашлиджвари"] = new(VakeSaburtalo, "Vashlijvari"),
        ["Вера"] = new(OldTbilisi, "Vera"),
        ["Глдани"] = new(GldaniNadzaladevi, "Gldani"),
        ["Дигоми"] = new(DidubeChugureti, "Digomi"),
        ["Дигоми Массив"] = new(VakeSaburtalo, "Digomi 1 - 9"),
        ["Диди Дигоми"] = new(VakeSaburtalo, "Didi digomi"),
        ["Дидубе"] = new(DidubeChugureti, "Didube"),
        ["Исани"] = new(IsaniSamgori, "Isani"),
        ["Кукия"] = new(DidubeChugureti, "Kukia"),
        ["Лиси"] = new(VakeSaburtalo, "Lisi lake"),
        ["Мтацминда"] = new(OldTbilisi, "Mtatsminda"),
        ["Надзаладеви"] = new(GldaniNadzaladevi, "Nadzaladevi"),
        ["Нуцубидзе плато"] = new(VakeSaburtalo, "Nutsubidze plateau"),
        ["Ортачала"] = new(IsaniSamgori, "Ortachala"),
        ["Сабуртало"] = new(VakeSaburtalo, "Saburtalo"),
        ["Самгори"] = new(IsaniSamgori, "Samgori"),
        ["Сололаки"] = new(OldTbilisi, "Sololaki"),
        ["Чугурети"] = new(DidubeChugureti, "Chugureti"),
    };

    /// <summary>
    /// The English district and subdistrict for a Russian area name. A name that is not known, and an area that
    /// already has a subdistrict, come back unchanged.
    /// </summary>
    public static FlatArea Normalize(string? district, string? subdistrict)
    {
        return subdistrict is null && district is not null && Russian.TryGetValue(district.Trim(), out var area)
            ? area
            : new FlatArea(district, subdistrict);
    }
}
