using System.Security.Cryptography;
using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Listening;

/// <summary>Listening time of one member.</summary>
public sealed record ListenerStats(string DisplayName, TimeSpan Total);

/// <summary>
/// Personal stream links (D-015) and listening sessions reported by Icecast (D-021).
/// </summary>
public sealed class ListeningService(RadioDbContext db, IOptions<RadioOptions> options, TimeProvider time)
{
    /// <summary>The member's active token, created on first use.</summary>
    public async Task<StreamToken> GetOrCreateTokenAsync(Member member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var token = await db.StreamTokens.SingleOrDefaultAsync(t => t.MemberId == member.Id && t.RevokedAt == null, cancellationToken);
        if (token is not null)
        {
            return token;
        }

        token = NewToken(member);
        db.StreamTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return token;
    }

    /// <summary>Revokes the current token (e.g. the link leaked) and issues a new one.</summary>
    public async Task<StreamToken> RotateTokenAsync(Member member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var now = time.GetUtcNow().UtcDateTime;
        await db.StreamTokens
            .Where(t => t.MemberId == member.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        var token = NewToken(member);
        db.StreamTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return token;
    }

    public Uri StreamLink(StreamToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return new Uri($"{options.Value.StreamUrl}?token={token.Value}");
    }

    /// <summary>
    /// A player connected with <paramref name="tokenValue"/>. Returns false for an unknown
    /// or revoked token, so Icecast refuses the listener.
    /// </summary>
    public async Task<bool> ConnectAsync(string tokenValue, string clientId, CancellationToken cancellationToken)
    {
        var token = await db.StreamTokens.SingleOrDefaultAsync(t => t.Value == tokenValue && t.RevokedAt == null, cancellationToken);
        if (token is null)
        {
            return false;
        }

        db.ListenSessions.Add(new ListenSession
        {
            MemberId = token.MemberId,
            StreamTokenId = token.Id,
            IcecastClientId = clientId,
            StartedAt = time.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task DisconnectAsync(string clientId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await db.ListenSessions
            .Where(s => s.IcecastClientId == clientId && s.EndedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), cancellationToken);
    }

    /// <summary>Members listening right now (several players of one member count once).</summary>
    public Task<int> CountListenersAsync(CancellationToken cancellationToken) =>
        db.ListenSessions.Where(s => s.EndedAt == null).Select(s => s.MemberId).Distinct().CountAsync(cancellationToken);

    /// <summary>Listening time per member since <paramref name="since"/> (all time when null), longest first.</summary>
    public async Task<IReadOnlyList<ListenerStats>> GetStatsAsync(DateTime? since, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var query = db.ListenSessions.AsNoTracking();
        if (since is { } from)
        {
            query = query.Where(s => s.EndedAt == null || s.EndedAt > from);
        }

        var sessions = await query
            .Select(s => new { s.MemberId, s.Member.DisplayName, s.StartedAt, s.EndedAt })
            .ToListAsync(cancellationToken);

        return sessions
            .GroupBy(s => s.MemberId)
            .Select(g => new ListenerStats(
                g.First().DisplayName,
                g.Aggregate(TimeSpan.Zero, (total, s) =>
                {
                    var start = since is { } from && s.StartedAt < from ? from : s.StartedAt;
                    var end = s.EndedAt ?? now;
                    return end > start ? total + (end - start) : total;
                })))
            .Where(s => s.Total > TimeSpan.Zero)
            .OrderByDescending(s => s.Total)
            .ToList();
    }

    private StreamToken NewToken(Member member) => new()
    {
        MemberId = member.Id,
        Value = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
        CreatedAt = time.GetUtcNow().UtcDateTime,
    };
}
