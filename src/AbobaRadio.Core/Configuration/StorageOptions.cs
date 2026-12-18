using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Core.Configuration;

/// <summary>
/// Where the bot keeps its SQLite database and audio files.
/// Bound from the <c>Storage</c> configuration section (env: <c>Storage__*</c>).
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Path to the SQLite database file.</summary>
    [Required]
    public string DatabasePath { get; set; } = "data/abobaradio.db";

    /// <summary>Root folder for audio files (tracks and intros).</summary>
    [Required]
    public string MediaPath { get; set; } = "media";
}
