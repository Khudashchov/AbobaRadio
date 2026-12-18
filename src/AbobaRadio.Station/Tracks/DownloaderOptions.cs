using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Station.Tracks;

/// <summary>
/// Link downloads with yt-dlp (D-017). Bound from the <c>Downloader</c> section (env: <c>Downloader__*</c>).
/// </summary>
public sealed class DownloaderOptions
{
    public const string SectionName = "Downloader";

    /// <summary>yt-dlp executable; the bot image puts it on PATH.</summary>
    [Required(AllowEmptyStrings = false)]
    public string YtDlpPath { get; set; } = "yt-dlp";

    /// <summary>Longest track accepted by link.</summary>
    [Range(1, 180)]
    public int MaxDurationMinutes { get; set; } = 15;

    /// <summary>
    /// Hosts a link may point to. Anything else is refused, so yt-dlp never fetches
    /// arbitrary or internal addresses. Subdomains are allowed. The defaults live in
    /// <c>appsettings.json</c>: the configuration binder appends to an array, so a default
    /// here could not be overridden.
    /// </summary>
    [MinLength(1)]
    public string[] AllowedHosts { get; set; } = [];
}
