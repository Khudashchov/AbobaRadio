namespace AbobaRadio.Core.Localization;

/// <summary>
/// All user-facing bot messages for one language. Every text lives here,
/// handlers never hard-code strings.
/// </summary>
public sealed record BotTexts
{
    public required string Welcome { get; init; }

    public required string UnknownCommand { get; init; }
}
