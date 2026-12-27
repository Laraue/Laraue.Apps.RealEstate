namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// Everything the bot says, in one language. All the texts are required, so a language can not miss one.
/// </summary>
public sealed record BotTexts
{
    public required string Welcome { get; init; }
    public required string ChooseRooms { get; init; }
    public required string ChooseBudget { get; init; }
    public required string Any { get; init; }

    /// <summary>
    /// {0} is the price, such as "$50,000".
    /// </summary>
    public required string PriceUpTo { get; init; }

    /// <summary>
    /// {0} is the price, such as "$50,000".
    /// </summary>
    public required string PriceFrom { get; init; }

    public required string BestFlats { get; init; }
    public required string BestFlatsExplanation { get; init; }
    public required string NothingFound { get; init; }
    public required string NewFlats { get; init; }

    /// <summary>
    /// {0} is the number of rooms.
    /// </summary>
    public required string Rooms { get; init; }

    public required string Studio { get; init; }

    /// <summary>
    /// {0} is the floor and {1} is the number of floors in the house.
    /// </summary>
    public required string Floor { get; init; }

    /// <summary>
    /// {0} is the grade, from 0 to 6.
    /// </summary>
    public required string Renovation { get; init; }

    public required string SquareMeters { get; init; }
    public required string OpenAllOnSite { get; init; }
    public required string NotifyMe { get; init; }
    public required string ChangeSearch { get; init; }
    public required string NotificationsAreOn { get; init; }
    public required string NotificationsAreOff { get; init; }
    public required string TurnOn { get; init; }
    public required string TurnOff { get; init; }
    public required string TurnOffNotifications { get; init; }
    public required string UseButtons { get; init; }
    public required string SearchCommand { get; init; }
    public required string NotificationsCommand { get; init; }

    public static BotTexts For(BotLanguage language)
    {
        return language switch
        {
            BotLanguage.English => English,
            BotLanguage.Russian => Russian,
            BotLanguage.Georgian => Georgian,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
        };
    }

    private static readonly BotTexts English = new()
    {
        Welcome = "Hi! I find flats for sale in Tbilisi with the best mix of price and renovation.",
        ChooseRooms = "How many rooms do you need?",
        ChooseBudget = "What is your budget?",
        Any = "Any",
        PriceUpTo = "Up to {0}",
        PriceFrom = "From {0}",
        BestFlats = "Best value flats",
        BestFlatsExplanation = "The renovation grade is set by a model from the photos, it can be wrong. Flats with risk flags are hidden.",
        NothingFound = "There are no flats like this now. Try another budget or number of rooms.",
        NewFlats = "New flats for your search",
        Rooms = "rooms: {0}",
        Studio = "studio",
        Floor = "floor {0}/{1}",
        Renovation = "renovation {0}/6",
        SquareMeters = "m²",
        OpenAllOnSite = "All flats on the site",
        NotifyMe = "🔔 Notify me about new ones",
        ChangeSearch = "Change search",
        NotificationsAreOn = "🔔 Notifications are on. When new flats for your search appear, I will write to you, at most once a day.",
        NotificationsAreOff = "🔕 Notifications are off.",
        TurnOn = "Turn on",
        TurnOff = "Turn off",
        TurnOffNotifications = "🔕 Turn off notifications",
        UseButtons = "I only understand buttons. Tap /search to find a flat.",
        SearchCommand = "Find a flat",
        NotificationsCommand = "Notifications about new flats",
    };

    private static readonly BotTexts Russian = new()
    {
        Welcome = "Привет! Я нахожу квартиры на продажу в Тбилиси с лучшим сочетанием цены и ремонта.",
        ChooseRooms = "Сколько комнат вам нужно?",
        ChooseBudget = "Какой у вас бюджет?",
        Any = "Не важно",
        PriceUpTo = "До {0}",
        PriceFrom = "От {0}",
        BestFlats = "Самые выгодные квартиры",
        BestFlatsExplanation = "Оценку ремонта ставит модель по фото, она может ошибаться. Квартиры с признаками риска скрыты.",
        NothingFound = "Сейчас таких квартир нет. Попробуйте другой бюджет или число комнат.",
        NewFlats = "Новые квартиры по вашему поиску",
        Rooms = "комнат: {0}",
        Studio = "студия",
        Floor = "этаж {0}/{1}",
        Renovation = "ремонт {0}/6",
        SquareMeters = "м²",
        OpenAllOnSite = "Все квартиры на сайте",
        NotifyMe = "🔔 Сообщать о новых",
        ChangeSearch = "Изменить поиск",
        NotificationsAreOn = "🔔 Уведомления включены. Когда появятся новые квартиры по вашему поиску, я напишу, не чаще раза в день.",
        NotificationsAreOff = "🔕 Уведомления выключены.",
        TurnOn = "Включить",
        TurnOff = "Выключить",
        TurnOffNotifications = "🔕 Выключить уведомления",
        UseButtons = "Я понимаю только кнопки. Нажмите /search, чтобы найти квартиру.",
        SearchCommand = "Найти квартиру",
        NotificationsCommand = "Уведомления о новых квартирах",
    };

    private static readonly BotTexts Georgian = new()
    {
        Welcome = "გამარჯობა! ვეძებ გასაყიდ ბინებს თბილისში ფასისა და რემონტის საუკეთესო თანაფარდობით.",
        ChooseRooms = "რამდენი ოთახი გჭირდებათ?",
        ChooseBudget = "რა ბიუჯეტი გაქვთ?",
        Any = "ნებისმიერი",
        PriceUpTo = "{0}-მდე",
        PriceFrom = "{0}-დან",
        BestFlats = "ყველაზე ხელსაყრელი ბინები",
        BestFlatsExplanation = "რემონტის შეფასებას აყენებს მოდელი ფოტოების მიხედვით, მას შეუძლია შეცდომა. რისკის ნიშნების მქონე ბინები დამალულია.",
        NothingFound = "ახლა ასეთი ბინები არ არის. სცადეთ სხვა ბიუჯეტი ან ოთახების რაოდენობა.",
        NewFlats = "ახალი ბინები თქვენი ძებნის მიხედვით",
        Rooms = "ოთახი: {0}",
        Studio = "სტუდიო",
        Floor = "სართული {0}/{1}",
        Renovation = "რემონტი {0}/6",
        SquareMeters = "მ²",
        OpenAllOnSite = "ყველა ბინა საიტზე",
        NotifyMe = "🔔 შემატყობინეთ ახლების შესახებ",
        ChangeSearch = "ძებნის შეცვლა",
        NotificationsAreOn = "🔔 შეტყობინებები ჩართულია. როცა თქვენი ძებნის შესაბამისი ახალი ბინები გამოჩნდება, მოგწერთ, დღეში მაქსიმუმ ერთხელ.",
        NotificationsAreOff = "🔕 შეტყობინებები გამორთულია.",
        TurnOn = "ჩართვა",
        TurnOff = "გამორთვა",
        TurnOffNotifications = "🔕 შეტყობინებების გამორთვა",
        UseButtons = "მხოლოდ ღილაკები მესმის. ბინის მოსაძებნად დააჭირეთ /search.",
        SearchCommand = "ბინის პოვნა",
        NotificationsCommand = "შეტყობინებები ახალი ბინების შესახებ",
    };
}
