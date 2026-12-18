using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Members;

/// <summary>Telegram user data the bot sees on every update.</summary>
public sealed record MemberProfile(long TelegramUserId, string? Username, string DisplayName, string? LanguageCode);

public enum AdminChangeResult
{
    Done,
    NotOwner,
    MemberNotFound,
    CannotChangeOwner,
}

/// <summary>Registers members (D-011) and manages admin rights (D-018, D-026).</summary>
public sealed class MemberService(RadioDbContext db, IOptions<RadioOptions> options, TimeProvider time)
{
    private long OwnerId => options.Value.OwnerTelegramId;

    public bool IsOwner(Member member) => OwnerId != 0 && member.TelegramUserId == OwnerId;

    /// <summary>Finds or creates the member and refreshes their Telegram profile.</summary>
    public async Task<Member> EnsureAsync(MemberProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var member = await db.Members.SingleOrDefaultAsync(m => m.TelegramUserId == profile.TelegramUserId, cancellationToken);
        if (member is null)
        {
            member = new Member
            {
                TelegramUserId = profile.TelegramUserId,
                DisplayName = profile.DisplayName,
                JoinedAt = time.GetUtcNow().UtcDateTime,
            };
            db.Members.Add(member);
        }

        member.Username = profile.Username;
        member.DisplayName = profile.DisplayName;
        member.LanguageCode = profile.LanguageCode;

        // The owner from config is always an admin, even after a manual revoke in the database.
        if (IsOwner(member))
        {
            member.IsAdmin = true;
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return member;
    }

    /// <summary>All members, admins first, then by name.</summary>
    public async Task<IReadOnlyList<Member>> ListAsync(CancellationToken cancellationToken) =>
        await db.Members
            .AsNoTracking()
            .OrderByDescending(m => m.IsAdmin)
            .ThenBy(m => m.DisplayName)
            .ToListAsync(cancellationToken);

    /// <summary>Finds a member by <c>@username</c> or numeric Telegram id.</summary>
    public Task<Member?> FindAsync(string reference, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);

        var value = reference.Trim();
        if (long.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var telegramId))
        {
            return db.Members.SingleOrDefaultAsync(m => m.TelegramUserId == telegramId, cancellationToken);
        }

        // Telegram usernames are ASCII and case-insensitive; SQLite's NOCASE collation compares ASCII.
        var username = value.TrimStart('@');
        return db.Members.FirstOrDefaultAsync(m => EF.Functions.Collate(m.Username, "NOCASE") == username, cancellationToken);
    }

    /// <summary>Grants or revokes admin rights; only the owner can do it (D-026).</summary>
    public async Task<(AdminChangeResult Result, Member? Target)> SetAdminAsync(
        Member actor,
        string targetReference,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!IsOwner(actor))
        {
            return (AdminChangeResult.NotOwner, null);
        }

        var target = await FindAsync(targetReference, cancellationToken);
        if (target is null)
        {
            return (AdminChangeResult.MemberNotFound, null);
        }

        if (IsOwner(target))
        {
            return (AdminChangeResult.CannotChangeOwner, target);
        }

        target.IsAdmin = isAdmin;
        await db.SaveChangesAsync(cancellationToken);
        return (AdminChangeResult.Done, target);
    }
}
