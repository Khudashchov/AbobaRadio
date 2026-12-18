using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Tests;

public sealed class DataModelTests
{
    private const int SqliteConstraintError = 19;

    private static readonly DateTime Now = new(2026, 12, 18, 18, 0, 0, DateTimeKind.Utc);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_CoverTheModel()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();

        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Ct));
    }

    [Fact]
    public async Task FullGraph_RoundTrips()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);

        await using (var db = database.CreateContext())
        {
            var member = NewMember(1);
            var track = new Track
            {
                Source = TrackSource.Friend,
                Origin = TrackOrigin.Link,
                State = TrackState.Ready,
                Title = "Song",
                SourceUrl = "https://example.com/watch?v=1",
                FilePath = "friends/1.mp3",
                AddedBy = member,
                AddedAt = Now,
                Intro = new Intro { Kind = IntroKind.Tts, Text = "Привіт!", CreatedAt = Now },
                Slot = new PlaylistSlot { Position = PlaylistSlot.PositionStep },
            };
            var token = new StreamToken { Member = member, Value = "token-1", CreatedAt = Now };
            var play = new Play { Track = track, WithIntro = true, StartedAt = Now };
            play.SkipVotes.Add(new SkipVote { Member = member, CreatedAt = Now });

            db.AddRange(member, track, token, play);
            db.ListenSessions.Add(new ListenSession { Member = member, StreamToken = token, IcecastClientId = "42", StartedAt = Now });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = database.CreateContext())
        {
            var track = await db.Tracks
                .Include(t => t.AddedBy)
                .Include(t => t.Intro)
                .Include(t => t.Slot)
                .SingleAsync(Ct);

            Assert.Equal(1, track.AddedBy!.TelegramUserId);
            Assert.Equal(IntroPlacement.BeforeTrack, track.Intro!.Placement);
            Assert.Equal(PlaylistSlot.PositionStep, track.Slot!.Position);
            Assert.Equal(DateTimeKind.Utc, track.AddedAt.Kind);
            Assert.Equal(Now, track.AddedAt);

            var play = await db.Plays.Include(p => p.SkipVotes).SingleAsync(Ct);
            Assert.Single(play.SkipVotes);
            Assert.Null(play.EndedAt);
            Assert.Equal(1, await db.ListenSessions.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Enums_AreStoredAsText()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();
        db.Tracks.Add(NewTrack());
        await db.SaveChangesAsync(Ct);

        var source = await db.Database.SqlQuery<string>($"SELECT Source AS Value FROM Tracks").SingleAsync(Ct);

        Assert.Equal("Base", source);
    }

    [Fact]
    public async Task Member_TelegramIdIsUnique()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();
        db.Members.AddRange(NewMember(7), NewMember(7));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task SkipVote_OnePerMemberPerPlay()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        int memberId;
        long playId;
        await using (var db = database.CreateContext())
        {
            var member = NewMember(1);
            var play = new Play { Track = NewTrack(), StartedAt = Now };
            play.SkipVotes.Add(new SkipVote { Member = member, CreatedAt = Now });
            db.AddRange(member, play);
            await db.SaveChangesAsync(Ct);
            (memberId, playId) = (member.Id, play.Id);
        }

        await using (var db = database.CreateContext())
        {
            db.SkipVotes.Add(new SkipVote { MemberId = memberId, PlayId = playId, CreatedAt = Now });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        }
    }

    [Fact]
    public async Task PlaylistSlot_PositionIsUnique()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();
        var first = NewTrack();
        first.Slot = new PlaylistSlot { Position = 1 };
        var second = NewTrack();
        second.Slot = new PlaylistSlot { Position = 1 };
        db.Tracks.AddRange(first, second);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task StreamToken_OneActivePerMember()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();
        var member = NewMember(1);
        db.StreamTokens.AddRange(
            new StreamToken { Member = member, Value = "old", CreatedAt = Now, RevokedAt = Now },
            new StreamToken { Member = member, Value = "current", CreatedAt = Now });
        await db.SaveChangesAsync(Ct);

        db.StreamTokens.Add(new StreamToken { Member = member, Value = "second-active", CreatedAt = Now });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Track_WithPlays_CannotBeDeleted()
    {
        await using var database = await TestDatabase.CreateAsync(Ct);
        await using var db = database.CreateContext();
        var track = NewTrack();
        db.Plays.Add(new Play { Track = track, StartedAt = Now });
        await db.SaveChangesAsync(Ct);

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.Tracks.ExecuteDeleteAsync(Ct));

        Assert.Equal(SqliteConstraintError, error.SqliteErrorCode);
        Assert.Contains("FOREIGN KEY", error.Message, StringComparison.Ordinal);
    }

    private static Member NewMember(long telegramUserId) =>
        new() { TelegramUserId = telegramUserId, DisplayName = $"User {telegramUserId}", JoinedAt = Now };

    private static Track NewTrack() =>
        new() { Source = TrackSource.Base, Origin = TrackOrigin.File, State = TrackState.Ready, Title = "Base song", AddedAt = Now };
}
