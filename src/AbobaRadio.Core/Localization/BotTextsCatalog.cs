namespace AbobaRadio.Core.Localization;

/// <summary>
/// Picks the message set for a member based on their Telegram language (D-020).
/// </summary>
public sealed class BotTextsCatalog
{
    private readonly BotTexts _ukrainian = new()
    {
        Welcome = "Привіт! Це AbobaRadio, радіо для нашої компанії. Скоро тут можна буде додавати треки й слухати ефір.",
        UnknownCommand = "Не знаю такої команди.",
    };

    private readonly BotTexts _english = new()
    {
        Welcome = "Hi! This is AbobaRadio, the radio for our crew. Soon you will be able to add tracks and listen to the stream here.",
        UnknownCommand = "I don't know that command.",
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
