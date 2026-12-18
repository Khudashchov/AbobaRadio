using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Playout;
using AbobaRadio.Station.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class BaseLibraryAndAnnouncementTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sync_AddsNewFiles_RemovesVanished_AndBringsBackReturned()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        station.WriteMedia("base/Artist - Song.mp3");
        station.WriteMedia("base/sub/tagged.flac");
        station.WriteMedia("base/notes.txt");
        station.Probe.Tags["tagged.flac"] = new AudioFileTags("Real Title", "Real Artist", 200_000);

        var first = await SyncAsync(station);

        Assert.Equal(new BaseLibraryChanges(2, 0), first);
        await using (var db = station.CreateContext())
        {
            var tracks = await db.Tracks.Include(t => t.Slot).OrderBy(t => t.FilePath).ToListAsync(Ct);
            Assert.Equal(["base/Artist - Song.mp3", "base/sub/tagged.flac"], tracks.Select(t => t.FilePath));
            Assert.All(tracks, t => Assert.Equal(TrackSource.Base, t.Source));
            Assert.All(tracks, t => Assert.NotNull(t.Slot));
            Assert.Equal(("Artist", "Song"), (tracks[0].Artist, tracks[0].Title));
            Assert.Equal(("Real Artist", "Real Title", 200_000), (tracks[1].Artist, tracks[1].Title, tracks[1].DurationMs));
        }

        Assert.Equal(new BaseLibraryChanges(0, 0), await SyncAsync(station));

        File.Delete(Path.Combine(station.MediaRoot, "base/Artist - Song.mp3"));
        Assert.Equal(new BaseLibraryChanges(0, 1), await SyncAsync(station));

        station.WriteMedia("base/Artist - Song.mp3");
        Assert.Equal(new BaseLibraryChanges(1, 0), await SyncAsync(station));
        await using (var db = station.CreateContext())
        {
            Assert.Equal(2, await db.PlaylistSlots.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Prepare_RendersLinesForUpcomingTracks_AndDropsAiredOnes()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(7);
        var friend = await station.AddSlottedTrackAsync("Stefania", 1024, member);
        var base1 = await station.AddSlottedTrackAsync("Zlyva", 2048);

        await PrepareAsync(station);

        Assert.True(File.Exists(Path.Combine(station.MediaRoot, HostAnnouncements.PathFor(friend.Id))));
        Assert.True(File.Exists(Path.Combine(station.MediaRoot, HostAnnouncements.PathFor(base1.Id))));
        Assert.Contains(station.Speech.Spoken, line => line.Contains("Stefania", StringComparison.Ordinal) && line.Contains("User 7", StringComparison.Ordinal));

        // Both aired; the first is no longer upcoming or on air, so its line goes.
        await using (var scope = station.Scope())
        {
            var playlist = scope.ServiceProvider.GetRequiredService<PlaylistService>();
            await playlist.AdvanceAsync(Ct);
            await playlist.AdvanceAsync(Ct);
        }

        station.Speech.Spoken.Clear();
        await PrepareAsync(station);
        Assert.False(File.Exists(Path.Combine(station.MediaRoot, HostAnnouncements.PathFor(friend.Id))));
        Assert.True(File.Exists(Path.Combine(station.MediaRoot, HostAnnouncements.PathFor(base1.Id))));
    }

    [Fact]
    public async Task Prepare_RendersTextIntroThatFailedEarlier()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(7);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member);
        await using (var db = station.CreateContext())
        {
            db.Intros.Add(new Intro { TrackId = track.Id, Kind = IntroKind.Tts, Text = "Привіт усім" });
            await db.SaveChangesAsync(Ct);
        }

        await PrepareAsync(station);

        Assert.Equal(["Привіт усім"], station.Speech.Spoken);
        await using var check = station.CreateContext();
        Assert.Equal($"intros/{track.Id}-host.wav", (await check.Intros.SingleAsync(Ct)).FilePath);
    }

    private static async Task<BaseLibraryChanges> SyncAsync(TestStation station)
    {
        await using var scope = station.Scope();
        return await scope.ServiceProvider.GetRequiredService<BaseLibrary>().SyncAsync(Ct);
    }

    private static async Task PrepareAsync(TestStation station)
    {
        await using var scope = station.Scope();
        await scope.ServiceProvider.GetRequiredService<HostAnnouncements>().PrepareAsync(Ct);
    }
}
