using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class TrackServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AddFile_SavesAudio_AndPutsTrackIntoRotation()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        await using var scope = station.Scope();
        var track = await scope.ServiceProvider.GetRequiredService<TrackService>().AddFileAsync(
            member,
            new AudioFileInfo("Song", "Band", 180, "file-1", ".MP3"),
            (stream, ct) => stream.WriteAsync(new byte[] { 1, 2 }, ct).AsTask(),
            Ct);

        Assert.Equal(TrackState.Ready, track.State);
        Assert.Equal($"friends/{track.Id}.mp3", track.FilePath);
        Assert.Equal(180_000, track.DurationMs);
        Assert.True(File.Exists(Path.Combine(station.MediaRoot, "friends", $"{track.Id}.mp3")));

        await using var db = station.CreateContext();
        Assert.True(await db.PlaylistSlots.AnyAsync(s => s.TrackId == track.Id, Ct));
    }

    [Fact]
    public async Task AddFile_WhenDownloadFails_MarksTrackFailed()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        await using var scope = station.Scope();
        await Assert.ThrowsAsync<IOException>(() => scope.ServiceProvider.GetRequiredService<TrackService>().AddFileAsync(
            member,
            new AudioFileInfo("Song", null, null, "file-1", ".mp3"),
            (_, _) => throw new IOException("network"),
            Ct));

        await using var db = station.CreateContext();
        var track = await db.Tracks.SingleAsync(Ct);
        Assert.Equal(TrackState.Failed, track.State);
        Assert.Empty(Directory.GetFiles(Path.Combine(station.MediaRoot, "friends")));
    }

    [Theory]
    [InlineData("https://example.com/song.mp3")]
    [InlineData("http://icecast:8000/admin")]
    [InlineData("https://notyoutube.com/watch?v=1")]
    public async Task AddLink_FromOtherHosts_IsRefused(string link)
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        await using var scope = station.Scope();
        var (result, track) = await scope.ServiceProvider.GetRequiredService<TrackService>().AddLinkAsync(member, new Uri(link), Ct);

        Assert.Equal(AddLinkResult.HostNotAllowed, result);
        Assert.Null(track);
    }

    [Fact]
    public async Task Link_IsDownloaded_ThenReady()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        int trackId;
        await using (var scope = station.Scope())
        {
            var (result, track) = await scope.ServiceProvider.GetRequiredService<TrackService>()
                .AddLinkAsync(member, new Uri("https://music.youtube.com/watch?v=abc"), Ct);
            Assert.Equal(AddLinkResult.Queued, result);
            Assert.Equal(TrackState.Pending, track!.State);
            trackId = track.Id;
        }

        await using (var scope = station.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<TrackService>().ProcessDownloadAsync(trackId, Ct);
        }

        await using var db = station.CreateContext();
        var ready = await db.Tracks.Include(t => t.Slot).SingleAsync(Ct);
        Assert.Equal(TrackState.Ready, ready.State);
        Assert.Equal("Downloaded song", ready.Title);
        Assert.Equal("Some artist", ready.Artist);
        Assert.Equal($"friends/{trackId}.mp3", ready.FilePath);
        Assert.NotNull(ready.Slot);
        Assert.Equal([("ready", trackId)], station.Events.Received);
    }

    [Fact]
    public async Task Link_DownloadFailure_IsReported()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        station.Downloader.Fail = true;

        await using var scope = station.Scope();
        var tracks = scope.ServiceProvider.GetRequiredService<TrackService>();
        var (_, track) = await tracks.AddLinkAsync(member, new Uri("https://youtu.be/abc"), Ct);
        await tracks.ProcessDownloadAsync(track!.Id, Ct);

        Assert.Equal(TrackState.Failed, (await tracks.GetAsync(track.Id, Ct))!.State);
        Assert.Equal([("failed", track.Id)], station.Events.Received);
    }

    [Fact]
    public async Task Remove_OwnTrackOrAsAdmin_ButNotSomeoneElses()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var owner = await station.AddMemberAsync(1);
        var stranger = await station.AddMemberAsync(2);
        var admin = await station.AddMemberAsync(3, isAdmin: true);
        var first = await station.AddSlottedTrackAsync("Mine", 1024, owner);
        var second = await station.AddSlottedTrackAsync("Also mine", 2048, owner);

        await using var scope = station.Scope();
        var tracks = scope.ServiceProvider.GetRequiredService<TrackService>();

        Assert.Equal(RemoveTrackResult.NotAllowed, (await tracks.RemoveAsync(stranger, first.Id, Ct)).Result);
        Assert.Equal(RemoveTrackResult.Removed, (await tracks.RemoveAsync(owner, first.Id, Ct)).Result);
        Assert.Equal(RemoveTrackResult.NotFound, (await tracks.RemoveAsync(owner, first.Id, Ct)).Result);
        Assert.Equal(RemoveTrackResult.Removed, (await tracks.RemoveAsync(admin, second.Id, Ct)).Result);

        await using var db = station.CreateContext();
        Assert.All(await db.Tracks.ToListAsync(Ct), t => Assert.Equal(TrackState.Removed, t.State));
        Assert.Empty(await db.PlaylistSlots.ToListAsync(Ct));
    }

    [Fact]
    public async Task ArchiveExpired_MovesOldFriendTracksOutOfRotation()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var old = await station.AddSlottedTrackAsync("Old", 1024, member);
        var baseTrack = await station.AddSlottedTrackAsync("Base", 2048);
        station.Time.Advance(TimeSpan.FromDays(10));
        var fresh = await station.AddSlottedTrackAsync("Fresh", 3072, member);
        station.Time.Advance(TimeSpan.FromDays(5));

        await using var scope = station.Scope();
        var archived = await scope.ServiceProvider.GetRequiredService<TrackService>().ArchiveExpiredAsync(Ct);

        Assert.Equal(1, archived);
        await using var db = station.CreateContext();
        var states = await db.Tracks.ToDictionaryAsync(t => t.Id, t => t.State, Ct);
        Assert.Equal(TrackState.Archived, states[old.Id]);
        Assert.Equal(TrackState.Ready, states[baseTrack.Id]);
        Assert.Equal(TrackState.Ready, states[fresh.Id]);
        Assert.False(await db.PlaylistSlots.AnyAsync(s => s.TrackId == old.Id, Ct));
    }
}
