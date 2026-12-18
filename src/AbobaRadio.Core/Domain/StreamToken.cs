namespace AbobaRadio.Core.Domain;

/// <summary>
/// Personal secret in a member's stream link (D-015, D-021). Icecast checks it on connect.
/// A member can have revoked tokens and at most one active one.
/// </summary>
public sealed class StreamToken
{
    public int Id { get; set; }

    public int MemberId { get; set; }

    public Member Member { get; set; } = null!;

    /// <summary>Random URL-safe value; unique.</summary>
    public required string Value { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? RevokedAt { get; set; }
}
