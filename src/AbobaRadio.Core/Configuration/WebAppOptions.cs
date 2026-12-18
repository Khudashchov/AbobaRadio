using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Core.Configuration;

/// <summary>
/// Telegram Mini App settings (D-030). Bound from the <c>WebApp</c> section (env: <c>WebApp__*</c>).
/// </summary>
public sealed class WebAppOptions
{
    public const string SectionName = "WebApp";

    /// <summary>
    /// Public HTTPS address of the Mini App, e.g. <c>https://radio.example.com/app/</c>.
    /// When empty the bot shows no "open radio" button (Telegram only opens HTTPS pages).
    /// </summary>
    public Uri? Url { get; set; }

    /// <summary>How long signed Telegram launch data stays valid.</summary>
    [Range(1, 24 * 30)]
    public int InitDataLifetimeHours { get; set; } = 24;

    /// <summary>Largest audio file accepted from the web app (the bot itself is limited to 20 MB by Telegram).</summary>
    [Range(1, 500)]
    public int MaxUploadMegabytes { get; set; } = 50;

    /// <summary>Largest recorded or uploaded voice intro.</summary>
    [Range(1, 100)]
    public int MaxVoiceMegabytes { get; set; } = 10;
}
