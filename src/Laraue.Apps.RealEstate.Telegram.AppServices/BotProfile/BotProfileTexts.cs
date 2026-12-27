namespace Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;

/// <summary>
/// What Telegram shows about the bot: in search, in its profile and before the first /start. Telegram search looks at the
/// name, so it has the words people search for. The limits of Telegram: name 64, short description 120, description 512
/// characters.
/// <para>
/// Change the texts only here. <see cref="BotProfileUpdater"/> compares them with what it set last time and not with
/// Telegram, so an edit made in @BotFather stays until the text here changes.
/// </para>
/// </summary>
/// <param name="LanguageCode">Whose Telegram shows the texts, an empty string for everyone without own ones.</param>
/// <param name="Commands">The menu, a line for each command: the command, a space and its description.</param>
public sealed record BotProfileTexts(
    string LanguageCode,
    string Name,
    string ShortDescription,
    string Description,
    string Commands)
{
    public static IReadOnlyList<BotProfileTexts> All { get; } =
    [
        new(
            LanguageCode: string.Empty,
            Name: "Tbilisi Flats for Sale",
            ShortDescription: "Best value flats and apartments for sale in Tbilisi. Pick rooms and budget, get new ones daily. Free, no signup.",
            Description: """
                I find flats for sale in Tbilisi with the best mix of price and renovation.
                • Choose the number of rooms and your budget
                • Get the 5 best value flats, those with risk flags are hidden
                • Turn on notifications about new ones, at most one message a day
                The renovation is graded by a model from the photos. Listings are from ss.ge and tbilisi-rent.ge.
                All flats: apartments.laraue.com
                Press Start.
                """,
            Commands: ToCommands(BotLanguage.English)),
        new(
            LanguageCode: BotLanguage.Russian.ToCode(),
            Name: "Квартиры в Тбилиси: продажа",
            ShortDescription: "Выгодные квартиры на продажу в Тбилиси. Выберите комнаты и бюджет, о новых напишу. Бесплатно, без регистрации.",
            Description: """
                Я нахожу квартиры на продажу в Тбилиси с лучшим сочетанием цены и ремонта.
                • Выберите число комнат и бюджет
                • Получите 5 самых выгодных квартир, варианты с признаками риска скрыты
                • Включите уведомления о новых, не чаще одного сообщения в день
                Ремонт оценивает модель по фото. Объявления с ss.ge и tbilisi-rent.ge.
                Все квартиры: apartments.laraue.com
                Нажмите «Старт».
                """,
            Commands: ToCommands(BotLanguage.Russian)),
        new(
            LanguageCode: BotLanguage.Georgian.ToCode(),
            Name: "ბინები თბილისში: იყიდება",
            ShortDescription: "ხელსაყრელი ბინები თბილისში. აირჩიეთ ოთახები და ბიუჯეტი, ახლებზე მოგწერთ. უფასოდ, რეგისტრაციის გარეშე.",
            Description: """
                ვეძებ გასაყიდ ბინებს თბილისში ფასისა და რემონტის საუკეთესო თანაფარდობით.
                • აირჩიეთ ოთახების რაოდენობა და ბიუჯეტი
                • მიიღეთ 5 ყველაზე ხელსაყრელი ბინა, რისკის ნიშნების მქონე ბინები დამალულია
                • ჩართეთ შეტყობინებები ახლების შესახებ, დღეში მაქსიმუმ ერთი
                რემონტს აფასებს მოდელი ფოტოების მიხედვით. განცხადებები ss.ge-დან და tbilisi-rent.ge-დან.
                ყველა ბინა: apartments.laraue.com
                დააჭირეთ „დაწყებას“.
                """,
            Commands: ToCommands(BotLanguage.Georgian)),
    ];

    private static string ToCommands(BotLanguage language)
    {
        var texts = BotTexts.For(language);

        // Telegram takes the commands without the slash
        return $"{BotRoutes.SearchCommand.TrimStart('/')} {texts.SearchCommand}\n"
            + $"{BotRoutes.NotificationsCommand.TrimStart('/')} {texts.NotificationsCommand}";
    }
}
