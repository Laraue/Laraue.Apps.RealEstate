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

    /// <summary>
    /// What "best value" means, it follows AdvertisementsSort.BestValue.
    /// </summary>
    public required string BestFlatsRanking { get; init; }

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
        Welcome = "Hi! I help you find a flat to buy in Tbilisi: I weigh the price against the finish and show you the best value.",
        ChooseRooms = "How many rooms do you need?",
        ChooseBudget = "What is your budget?",
        Any = "Any",
        PriceUpTo = "Up to {0}",
        PriceFrom = "From {0}",
        BestFlats = "Best value flats",
        BestFlatsRanking = "The better the renovation and the lower the price compared with similar flats, the higher the flat is on the list.",
        BestFlatsExplanation = "AI rates the renovation from the photos and can be wrong. Flats with risk flags are hidden.",
        NothingFound = "No flats match right now. Try a different budget or number of rooms.",
        NewFlats = "New flats matching your search",
        Rooms = "{0}-room",
        Studio = "studio",
        Floor = "floor {0}/{1}",
        Renovation = "renovation {0}/6",
        SquareMeters = "m²",
        OpenAllOnSite = "All flats on the site",
        NotifyMe = "🔔 Notify me about new flats",
        ChangeSearch = "Change search",
        NotificationsAreOn = "🔔 Notifications are on. I'll message you when new flats match your search, at most once a day.",
        NotificationsAreOff = "🔕 Notifications are off.",
        TurnOn = "Turn on",
        TurnOff = "Turn off",
        TurnOffNotifications = "🔕 Turn off notifications",
        UseButtons = "I can't reply to messages. Tap /search to find a flat.",
        SearchCommand = "Find a flat",
        NotificationsCommand = "New flat notifications",
    };

    private static readonly BotTexts Russian = new()
    {
        Welcome = "Привет! Помогу купить квартиру в Тбилиси: сравню цены с учётом ремонта и покажу самые выгодные варианты.",
        ChooseRooms = "Сколько комнат вам нужно?",
        ChooseBudget = "Какой у вас бюджет?",
        Any = "Неважно",
        PriceUpTo = "До {0}",
        PriceFrom = "От {0}",
        BestFlats = "Самые выгодные квартиры",
        BestFlatsRanking = "Чем лучше ремонт и ниже цена по сравнению с похожими квартирами, тем выше место в списке.",
        BestFlatsExplanation = "Ремонт оценивает нейросеть по фото, она может ошибаться. Квартиры с рисками скрыты.",
        NothingFound = "Сейчас таких квартир нет. Попробуйте изменить бюджет или число комнат.",
        NewFlats = "Новые квартиры по вашему запросу",
        Rooms = "{0}-комнатная",
        Studio = "студия",
        Floor = "этаж {0}/{1}",
        Renovation = "ремонт {0}/6",
        SquareMeters = "м²",
        OpenAllOnSite = "Все квартиры на сайте",
        NotifyMe = "🔔 Сообщать о новых квартирах",
        ChangeSearch = "Изменить запрос",
        NotificationsAreOn = "🔔 Уведомления включены. Я напишу, когда по вашему запросу появятся новые квартиры, но не чаще раза в день.",
        NotificationsAreOff = "🔕 Уведомления выключены.",
        TurnOn = "Включить",
        TurnOff = "Выключить",
        TurnOffNotifications = "🔕 Выключить уведомления",
        UseButtons = "Я не умею отвечать на сообщения. Чтобы найти квартиру, нажмите /search.",
        SearchCommand = "Найти квартиру",
        NotificationsCommand = "Уведомления о новых квартирах",
    };

    private static readonly BotTexts Georgian = new()
    {
        Welcome = "გამარჯობა! დაგეხმარებით თბილისში ბინის ყიდვაში: შევადარებ ფასებს რემონტის გათვალისწინებით და გაჩვენებთ ყველაზე ხელსაყრელ ვარიანტებს.",
        ChooseRooms = "რამდენი ოთახი გჭირდებათ?",
        ChooseBudget = "რა ბიუჯეტი გაქვთ?",
        Any = "ნებისმიერი",
        PriceUpTo = "{0}-მდე",
        PriceFrom = "{0}-დან",
        BestFlats = "ყველაზე ხელსაყრელი ბინები",
        BestFlatsRanking = "რაც უკეთესია რემონტი და რაც უფრო დაბალია ფასი მსგავს ბინებთან შედარებით, მით უფრო მაღლაა ბინა სიაში.",
        BestFlatsExplanation = "რემონტს ფოტოების მიხედვით ხელოვნური ინტელექტი აფასებს და შეიძლება შეცდეს. რისკის ნიშნების მქონე ბინები დამალულია.",
        NothingFound = "ამჟამად ასეთი ბინები არ არის. სცადეთ ბიუჯეტის ან ოთახების რაოდენობის შეცვლა.",
        NewFlats = "ახალი ბინები თქვენი მოთხოვნების მიხედვით",
        Rooms = "{0}-ოთახიანი",
        Studio = "სტუდიო",
        Floor = "სართული {0}/{1}",
        Renovation = "რემონტი {0}/6",
        SquareMeters = "მ²",
        OpenAllOnSite = "ყველა ბინა საიტზე",
        NotifyMe = "🔔 შემატყობინეთ ახალი ბინების შესახებ",
        ChangeSearch = "პარამეტრების შეცვლა",
        NotificationsAreOn = "🔔 შეტყობინებები ჩართულია. მოგწერთ, როცა თქვენი მოთხოვნების შესაბამისი ახალი ბინები გამოჩნდება, დღეში არაუმეტეს ერთხელ.",
        NotificationsAreOff = "🔕 შეტყობინებები გამორთულია.",
        TurnOn = "ჩართვა",
        TurnOff = "გამორთვა",
        TurnOffNotifications = "🔕 შეტყობინებების გამორთვა",
        UseButtons = "შეტყობინებებზე პასუხი არ შემიძლია. ბინის მოსაძებნად დააჭირეთ /search.",
        SearchCommand = "ბინის ძებნა",
        NotificationsCommand = "შეტყობინებები ახალი ბინების შესახებ",
    };
}
