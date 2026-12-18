using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Station.Playout;

/// <summary>
/// The on-air side (D-012, D-031): Liquidsoap and the base library.
/// Bound from the <c>Playout</c> section (env: <c>Playout__*</c>).
/// </summary>
public sealed class PlayoutOptions
{
    public const string SectionName = "Playout";

    /// <summary>Liquidsoap's HTTP control (harbor) inside compose; the bot posts <c>skip</c> there.</summary>
    [Required]
    public Uri LiquidsoapUrl { get; set; } = new("http://liquidsoap:8080/");

    /// <summary>Where Liquidsoap mounts the media root; paths in requests start with it.</summary>
    [Required]
    public string MediaRoot { get; set; } = "/media";

    /// <summary>How many upcoming tracks get their host announcement rendered in advance.</summary>
    [Range(1, 50)]
    public int AnnounceAhead { get; set; } = 5;

    /// <summary>How often the base library folder is scanned for new or removed files.</summary>
    [Range(1, 1440)]
    public int BaseScanMinutes { get; set; } = 10;

    /// <summary>ffprobe binary: reads tags and duration of base library files.</summary>
    [Required]
    public string FfprobePath { get; set; } = "ffprobe";
}
