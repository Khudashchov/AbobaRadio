namespace AbobaRadio.Core.Domain;

/// <summary>A Telegram user who opened the bot (D-011).</summary>
public sealed class Member
{
    public int Id { get; set; }

    /// <summary>Telegram user id; unique.</summary>
    public long TelegramUserId { get; set; }

    public string? Username { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>Telegram language code, used to pick bot texts (D-020).</summary>
    public string? LanguageCode { get; set; }

    /// <summary>Admins can skip, delete and reorder any track (D-018, D-019).</summary>
    public bool IsAdmin { get; set; }

    public DateTime JoinedAt { get; set; }

    public List<Track> Tracks { get; } = [];

    public List<StreamToken> StreamTokens { get; } = [];
}
