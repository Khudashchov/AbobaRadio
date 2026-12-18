using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Telegram;

/// <summary>
/// Telegram bot settings. Bound from the <c>Telegram</c> section
/// (env: <c>Telegram__BotToken</c>, set from <c>TELEGRAM_BOT_TOKEN</c> in compose).
/// </summary>
public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    /// <summary>Bot token from @BotFather.</summary>
    [Required(AllowEmptyStrings = false)]
    public string BotToken { get; set; } = string.Empty;
}
