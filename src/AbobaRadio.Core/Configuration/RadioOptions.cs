using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Core.Configuration;

/// <summary>
/// Station settings. Bound from the <c>Radio</c> configuration section (env: <c>Radio__*</c>).
/// </summary>
public sealed class RadioOptions
{
    public const string SectionName = "Radio";

    /// <summary>
    /// Telegram user id of the station owner, the first admin (D-026). The owner is the only
    /// one who can grant or revoke admin rights. Zero means nobody is the owner yet.
    /// </summary>
    [Range(0, long.MaxValue)]
    public long OwnerTelegramId { get; set; }

    /// <summary>Public stream address without the token, e.g. <c>https://radio.example.com/stream</c>.</summary>
    public string StreamUrl { get; set; } = "http://localhost/stream";

    /// <summary>How long a friend's track stays in rotation before it is archived (D-014).</summary>
    [Range(1, 365)]
    public int FriendTrackLifetimeDays { get; set; } = 14;
}
