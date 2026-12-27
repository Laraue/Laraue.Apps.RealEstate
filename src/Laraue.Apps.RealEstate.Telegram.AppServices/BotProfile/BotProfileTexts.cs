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
    // Telegram turns every domain into a link. An invisible character (word joiner) before the dot keeps the sources plain
    // text, so the site is the only link.
    private const string SsGe = "ss\u2060.ge";
    private const string TbilisiRent = "tbilisi-rent\u2060.ge";

    public static IReadOnlyList<BotProfileTexts> All { get; } =
    [
        new(
            LanguageCode: string.Empty,
            Name: "Tbilisi Flats for Sale",
            ShortDescription: "Find best value flats for sale in Tbilisi and hear about new ones. Free, no signup. apartments.laraue.com",
            Description: $"""
                I help you find a flat to buy in Tbilisi: I weigh the price against the finish.
                • Choose the number of rooms and your budget
                • See the 5 best value flats, without the ones that have risk flags
                • Turn on notifications about new flats, at most one message a day
                AI rates the renovation from the photos. Listings come from {SsGe} and {TbilisiRent}.
                All flats: apartments.laraue.com
                Press Start.
                """,
            Commands: ToCommands(BotLanguage.English)),
        new(
            LanguageCode: BotLanguage.Russian.ToCode(),
            Name: "Квартиры в Тбилиси: продажа",
            ShortDescription: "Помогу найти выгодную квартиру на продажу в Тбилиси и сообщу о новых. Бесплатно. apartments.laraue.com",
            Description: $"""
                Помогу купить квартиру в Тбилиси: сравню цены с учётом ремонта.
                • Укажите число комнат и бюджет
                • Посмотрите 5 самых выгодных вариантов, квартиры с рисками скрыты
                • Включите уведомления о новых предложениях, они приходят не чаще раза в день
                Ремонт оценивает нейросеть по фото. Объявления собраны с {SsGe} и {TbilisiRent}.
                Все квартиры: apartments.laraue.com
                Чтобы начать, нажмите кнопку внизу.
                """,
            Commands: ToCommands(BotLanguage.Russian)),
        new(
            LanguageCode: BotLanguage.Georgian.ToCode(),
            Name: "იყიდება ბინები თბილისში",
            ShortDescription: "დაგეხმარებით თბილისში ხელსაყრელი ბინის ყიდვაში და შეგატყობინებთ ახლების შესახებ. უფასოდ. apartments.laraue.com",
            Description: $"""
                დაგეხმარებით თბილისში ბინის ყიდვაში: შევადარებ ფასებს რემონტის გათვალისწინებით.
                • მიუთითეთ ოთახების რაოდენობა და ბიუჯეტი
                • ნახეთ 5 ყველაზე ხელსაყრელი ბინა, რისკის ნიშნების მქონე ბინები დამალულია
                • ჩართეთ შეტყობინებები ახალი ბინების შესახებ, დღეში არაუმეტეს ერთისა
                რემონტს ფოტოების მიხედვით ხელოვნური ინტელექტი აფასებს. განცხადებები აღებულია {SsGe}-დან და {TbilisiRent}-დან.
                ყველა ბინა: apartments.laraue.com
                დასაწყებად დააჭირეთ ქვემოთ მოცემულ ღილაკს.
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
