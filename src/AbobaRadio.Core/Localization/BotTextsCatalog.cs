namespace AbobaRadio.Core.Localization;

/// <summary>
/// Picks the message set for a member based on their Telegram language (D-020).
/// </summary>
public sealed class BotTextsCatalog
{
    private const string UkrainianHelp =
        """
        Що вмію:
        /app — відкрити радіо: ефір, черга, додавання треків і статистика в одному вікні
        • кинь аудіофайл або посилання на YouTube чи SoundCloud, і трек піде в ефір;
        /listen — твоє особисте посилання на ефір
        /now — що зараз грає
        /queue — що буде далі
        /skip — проголосувати за пропуск треку
        /my — твої треки (можна видалити)
        /stats — хто скільки слухав
        /help — ця підказка
        """;

    private const string EnglishHelp =
        """
        What I can do:
        /app — open the radio: on air, queue, adding tracks and stats in one window
        • send an audio file or a YouTube or SoundCloud link and the track goes on air;
        /listen — your personal stream link
        /now — what is playing
        /queue — what is next
        /skip — vote to skip the track
        /my — your tracks (you can delete them)
        /stats — who listened how long
        /help — this message
        """;

    private readonly BotTexts _ukrainian = new()
    {
        Welcome = "Привіт! Це AbobaRadio, радіо для нашої компанії. Закидай треки, а ведучий представить їх в ефірі.\n\n" + UkrainianHelp,
        CommandMenu =
        [
            new("app", "Відкрити радіо"),
            new("listen", "Особисте посилання на ефір"),
            new("now", "Що зараз грає"),
            new("queue", "Що буде далі"),
            new("skip", "Голосувати за пропуск"),
            new("my", "Мої треки"),
            new("stats", "Хто скільки слухав"),
            new("help", "Підказка"),
        ],
        Help = UkrainianHelp,
        OpenApp = "Відкрити радіо",
        AppPrompt = "Ефір, черга, додавання треків з представленням і статистика — усе тут:",
        AppUnavailable = "Веб-інтерфейс ще не налаштований: адміну треба вказати адресу WebApp__Url. Поки що користуйся командами.",
        AdminHelp =
            """
            Команди адміна:
            /skip — пропустити трек одразу
            /delete <номер> — видалити будь-який трек
            /move <номер> <місце> — переставити трек у черзі
            /shuffle — перемішати плейлист
            /admin <@нік або ID>, /unadmin <@нік або ID> — призначити або зняти адміна (лише власник)
            """,
        UnknownCommand = "Не знаю такої команди. Глянь /help.",
        SomethingWentWrong = "Щось пішло не так, спробуй ще раз.",

        AddPrompt = "Кидай аудіофайл або посилання на YouTube чи SoundCloud.",
        NotAudio = "Це не схоже на аудіо. Підходять mp3, m4a, aac, ogg, opus, flac і wav.",
        FileTooBig = "Файл завеликий: бот може прийняти до {0} МБ. Спробуй посилання.",
        FileFailed = "Не вдалося зберегти файл, спробуй ще раз.",
        LinkHostNotAllowed = "Таке посилання не підтримується. Можна YouTube або SoundCloud.",
        LinkQueued = "Завантажую трек за посиланням, напишу, коли буде готово.",
        TrackAdded = "Трек «{0}» у плейлисті (№{1}).",
        LinkFailed = "Не вийшло завантажити {0}. Можливо, трек довший за {1} хв, це плейлист або посилання не працює.",

        IntroAsk = "Додати представлення? Ведучий скаже його в ефірі. Без нього він просто назве трек.",
        IntroAwaitVoice = "Запиши голосове з представленням.",
        IntroAwaitText = "Напиши текст, ведучий його зачитає (до {0} символів).",
        IntroSaved = "Представлення збережено. Коли його ставити?",
        IntroSavedWithoutSpeech = "Текст збережено, але синтез голосу зараз не працює, озвучимо пізніше. Коли його ставити?",
        IntroTooLong = "Задовгий текст: максимум {0} символів.",
        IntroNone = "Ок, без представлення.",
        PlacementSaved = "Готово, представлення звучатиме {0}.",
        PlacementBefore = "перед треком",
        PlacementOver = "поверх початку треку",
        ButtonIntroVoice = "🎙 Голосове",
        ButtonIntroText = "✍️ Текст для ведучого",
        ButtonIntroNone = "Без представлення",
        ButtonPlaceBefore = "Перед треком",
        ButtonPlaceOver = "Поверх початку",
        ButtonDelete = "🗑 Видалити №{0}",
        ButtonSkip = "⏭ За пропуск",

        TrackNotFound = "Трек не знайдено.",
        NotYourTrack = "Це не твій трек.",
        TrackRemoved = "Трек «{0}» видалено.",
        MyTracksEmpty = "У тебе немає треків у ротації.",
        MyTracksHeader = "Твої треки:",
        Downloading = "завантажується",
        QueueEmpty = "Черга порожня. Закинь трек!",
        QueueHeader = "Далі в ефірі:",
        QueueMore = "…і ще {0}.",

        NowNothing = "Зараз нічого не грає.",
        NowPlaying = "🎵 Зараз в ефірі: {0}",
        NowAddedBy = "Закинув(-ла): {0}",

        SkipNothing = "Зараз нічого не грає, нема чого пропускати.",
        SkipCounted = "Голос зараховано: {0} з {1}.",
        SkipAlreadyVoted = "Ти вже проголосував(-ла): {0} з {1}.",
        SkippedByVote = "Більшість за: «{0}» пропускаємо.",
        SkippedByAdmin = "Пропущено: «{0}».",

        ListenLink = "Твоє особисте посилання на ефір:\n{0}\n\nВідкрий його в браузері, VLC чи радіо-застосунку, і ефір гратиме у фоні. Не ділися ним: /newlink видасть нове, а старе перестане працювати.",
        NewLink = "Нове посилання:\n{0}\n\nСтаре більше не працює.",
        StatsEmpty = "Ще ніхто не слухав ефір.",
        StatsWeek = "Хто скільки слухав за 7 днів:",
        StatsAllTime = "За весь час:",
        Duration = "{0} год {1} хв",

        AdminOnly = "Це може тільки адмін.",
        OwnerOnly = "Це може тільки власник радіо.",
        AdminUsage = "Напиши так: /admin @нік або /admin <Telegram ID>.",
        UnadminUsage = "Напиши так: /unadmin @нік або /unadmin <Telegram ID>.",
        AdminGranted = "{0} тепер адмін.",
        AdminRevoked = "{0} більше не адмін.",
        MemberNotFound = "Не знайшов такого учасника. Нехай спершу напише боту /start.",
        CannotChangeOwner = "Права власника змінити не можна.",
        DeleteUsage = "Напиши так: /delete <номер треку>. Номери є в /queue.",
        MoveUsage = "Напиши так: /move <номер треку> <місце в черзі>.",
        Moved = "Трек №{0} тепер на {1}-му місці в черзі.",
        NotInQueue = "Цього треку немає в черзі.",
        Shuffled = "Плейлист перемішано, нове коло почнеться з наступного треку.",
    };

    private readonly BotTexts _english = new()
    {
        Welcome = "Hi! This is AbobaRadio, the radio for our crew. Drop your tracks and the host will introduce them on air.\n\n" + EnglishHelp,
        CommandMenu =
        [
            new("app", "Open the radio"),
            new("listen", "Personal stream link"),
            new("now", "What is playing"),
            new("queue", "What is next"),
            new("skip", "Vote to skip"),
            new("my", "My tracks"),
            new("stats", "Who listened how long"),
            new("help", "Help"),
        ],
        Help = EnglishHelp,
        OpenApp = "Open the radio",
        AppPrompt = "On air, queue, adding tracks with an intro and stats, all in one place:",
        AppUnavailable = "The web app is not set up yet: the admin needs to set WebApp__Url. Use the commands for now.",
        AdminHelp =
            """
            Admin commands:
            /skip — skip the track at once
            /delete <number> — delete any track
            /move <number> <place> — move a track in the queue
            /shuffle — shuffle the playlist
            /admin <@username or ID>, /unadmin <@username or ID> — grant or revoke admin (owner only)
            """,
        UnknownCommand = "I don't know that command. See /help.",
        SomethingWentWrong = "Something went wrong, please try again.",

        AddPrompt = "Send an audio file or a YouTube or SoundCloud link.",
        NotAudio = "That doesn't look like audio. mp3, m4a, aac, ogg, opus, flac and wav work.",
        FileTooBig = "The file is too big: the bot accepts up to {0} MB. Try a link instead.",
        FileFailed = "Couldn't save the file, please try again.",
        LinkHostNotAllowed = "That link isn't supported. YouTube and SoundCloud work.",
        LinkQueued = "Downloading the track, I'll tell you when it's ready.",
        TrackAdded = "“{0}” is in the playlist (No. {1}).",
        LinkFailed = "Couldn't download {0}. The track may be longer than {1} min, a playlist, or the link is broken.",

        IntroAsk = "Add an intro? The host will say it on air. Without one the host just names the track.",
        IntroAwaitVoice = "Record a voice message with your intro.",
        IntroAwaitText = "Write the text and the host will read it (up to {0} characters).",
        IntroSaved = "Intro saved. When should it play?",
        IntroSavedWithoutSpeech = "Text saved, but speech synthesis is down right now; it will be voiced later. When should it play?",
        IntroTooLong = "Too long: {0} characters at most.",
        IntroNone = "OK, no intro.",
        PlacementSaved = "Done, the intro will play {0}.",
        PlacementBefore = "before the track",
        PlacementOver = "over the start of the track",
        ButtonIntroVoice = "🎙 Voice",
        ButtonIntroText = "✍️ Text for the host",
        ButtonIntroNone = "No intro",
        ButtonPlaceBefore = "Before the track",
        ButtonPlaceOver = "Over the start",
        ButtonDelete = "🗑 Delete No. {0}",
        ButtonSkip = "⏭ Vote to skip",

        TrackNotFound = "Track not found.",
        NotYourTrack = "That's not your track.",
        TrackRemoved = "“{0}” deleted.",
        MyTracksEmpty = "You have no tracks in rotation.",
        MyTracksHeader = "Your tracks:",
        Downloading = "downloading",
        QueueEmpty = "The queue is empty. Drop a track!",
        QueueHeader = "Coming up:",
        QueueMore = "…and {0} more.",

        NowNothing = "Nothing is playing right now.",
        NowPlaying = "🎵 On air: {0}",
        NowAddedBy = "Added by: {0}",

        SkipNothing = "Nothing is playing, nothing to skip.",
        SkipCounted = "Vote counted: {0} of {1}.",
        SkipAlreadyVoted = "You already voted: {0} of {1}.",
        SkippedByVote = "The majority has spoken: skipping “{0}”.",
        SkippedByAdmin = "Skipped: “{0}”.",

        ListenLink = "Your personal stream link:\n{0}\n\nOpen it in a browser, VLC or a radio app and it keeps playing in the background. Don't share it: /newlink gives you a new one and the old one stops working.",
        NewLink = "New link:\n{0}\n\nThe old one no longer works.",
        StatsEmpty = "Nobody has listened yet.",
        StatsWeek = "Listening time, last 7 days:",
        StatsAllTime = "All time:",
        Duration = "{0} h {1} min",

        AdminOnly = "Only an admin can do that.",
        OwnerOnly = "Only the radio owner can do that.",
        AdminUsage = "Usage: /admin @username or /admin <Telegram ID>.",
        UnadminUsage = "Usage: /unadmin @username or /unadmin <Telegram ID>.",
        AdminGranted = "{0} is now an admin.",
        AdminRevoked = "{0} is no longer an admin.",
        MemberNotFound = "No such member. They need to send /start to the bot first.",
        CannotChangeOwner = "The owner's rights can't be changed.",
        DeleteUsage = "Usage: /delete <track number>. Numbers are in /queue.",
        MoveUsage = "Usage: /move <track number> <place in the queue>.",
        Moved = "Track No. {0} is now at place {1} in the queue.",
        NotInQueue = "That track isn't in the queue.",
        Shuffled = "Playlist shuffled, the new round starts with the next track.",
    };

    /// <summary>Maps a Telegram <c>language_code</c> (IETF tag) to a bot language.</summary>
    public static BotLanguage ResolveLanguage(string? languageCode) =>
        languageCode is not null && languageCode.StartsWith("uk", StringComparison.OrdinalIgnoreCase)
            ? BotLanguage.Ukrainian
            : BotLanguage.English;

    public BotTexts For(BotLanguage language) => language switch
    {
        BotLanguage.Ukrainian => _ukrainian,
        BotLanguage.English => _english,
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    public BotTexts For(string? languageCode) => For(ResolveLanguage(languageCode));
}
