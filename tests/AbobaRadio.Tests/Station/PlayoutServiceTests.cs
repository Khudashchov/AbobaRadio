using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Playout;
using AbobaRadio.Station.Skips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class PlayoutServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Next_EmptyRotation_ReturnsNull()
    {
        await using var station = await TestStation.CreateAsync(Ct);

        Assert.Null(await NextAsync(station));
    }

    [Fact]
    public async Task Next_TrackWithoutIntro_IsQueuedUntilLiquidsoapStartsIt()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var a = await station.AddSlottedTrackAsync("A \"quoted\"", 1024, filePath: station.WriteMedia("base/a.mp3"));
        var b = await station.AddSlottedTrackAsync("B", 2048, filePath: station.WriteMedia("base/b.mp3"));

        var first = await NextAsync(station);
        Assert.StartsWith("annotate:kind=\"track\",play_id=\"", first, StringComparison.Ordinal);
        Assert.Contains("title=\"A 'quoted'\"", first, StringComparison.Ordinal);
        Assert.EndsWith(":/media/base/a.mp3", first, StringComparison.Ordinal);
        Assert.Null(await CurrentAsync(station));

        var playA = PlayId(first!);
        Assert.Equal(PlayStartResult.Started, await StartedAsync(station, playA));
        Assert.Equal(a.Id, (await CurrentAsync(station))!.TrackId);

        // Liquidsoap fetches the next item while A plays: A stays on air.
        var second = await NextAsync(station);
        Assert.EndsWith(":/media/base/b.mp3", second, StringComparison.Ordinal);
        Assert.Equal(a.Id, (await CurrentAsync(station))!.TrackId);

        station.Time.Advance(TimeSpan.FromMinutes(3));
        await StartedAsync(station, PlayId(second!));
        Assert.Equal(b.Id, (await CurrentAsync(station))!.TrackId);

        await using var db = station.CreateContext();
        var ended = await db.Plays.SingleAsync(p => p.Id == playA, Ct);
        Assert.Equal(PlayEndReason.Completed, ended.EndReason);
    }

    [Fact]
    public async Task Next_QueuedBeforeTheCurrentStartIsReported_IsNotTakenTwice()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        await station.AddSlottedTrackAsync("A", 1024, filePath: station.WriteMedia("base/a.mp3"));
        await station.AddSlottedTrackAsync("B", 2048, filePath: station.WriteMedia("base/b.mp3"));
        await station.AddSlottedTrackAsync("C", 3072, filePath: station.WriteMedia("base/c.mp3"));

        // Liquidsoap fetches B a moment before its report that A started arrives.
        var a = await NextAsync(station);
        station.Time.Advance(TimeSpan.FromSeconds(1));
        var b = await NextAsync(station);
        station.Time.Advance(TimeSpan.FromSeconds(1));
        await StartedAsync(station, PlayId(a!));

        var c = await NextAsync(station);

        Assert.EndsWith(":/media/base/b.mp3", b, StringComparison.Ordinal);
        Assert.EndsWith(":/media/base/c.mp3", c, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Next_IntroBeforeTrack_GivesIntroThenTrack()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(5);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member, station.WriteMedia("friends/1.mp3"));
        await AddIntroAsync(station, track, station.WriteMedia("intros/1-voice.ogg"), IntroPlacement.BeforeTrack);

        var intro = await NextAsync(station);
        var song = await NextAsync(station);

        Assert.StartsWith("annotate:kind=\"intro\"", intro, StringComparison.Ordinal);
        Assert.EndsWith(":/media/intros/1-voice.ogg", intro, StringComparison.Ordinal);
        Assert.StartsWith("annotate:kind=\"track\"", song, StringComparison.Ordinal);
        Assert.EndsWith(":/media/friends/1.mp3", song, StringComparison.Ordinal);
        Assert.Equal(PlayId(intro!), PlayId(song!));
    }

    [Fact]
    public async Task Next_IntroOverStart_RidesOnTheTrack()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(5);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member, station.WriteMedia("friends/1.mp3"));
        await AddIntroAsync(station, track, station.WriteMedia("intros/1-voice.webm"), IntroPlacement.OverTrackStart);

        var request = await NextAsync(station);

        Assert.Contains("kind=\"track\"", request, StringComparison.Ordinal);
        Assert.Contains("over_intro=\"/media/intros/1-voice.webm\"", request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Next_NoIntro_PlaysRenderedHostAnnouncementFirst()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var track = await station.AddSlottedTrackAsync("Song", 1024, filePath: station.WriteMedia("base/s.mp3"));
        station.WriteMedia(HostAnnouncements.PathFor(track.Id));

        var intro = await NextAsync(station);

        Assert.StartsWith("annotate:kind=\"intro\"", intro, StringComparison.Ordinal);
        Assert.EndsWith($":/media/intros/announce-{track.Id}.wav", intro, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Next_MissingFile_FailsThatPlayAndTakesTheNext()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        await station.AddSlottedTrackAsync("Gone", 1024, filePath: "base/gone.mp3");
        await station.AddSlottedTrackAsync("Here", 2048, filePath: station.WriteMedia("base/here.mp3"));

        var request = await NextAsync(station);

        Assert.EndsWith(":/media/base/here.mp3", request, StringComparison.Ordinal);
        await using var db = station.CreateContext();
        Assert.Contains(await db.Plays.ToListAsync(Ct), p => p.EndReason == PlayEndReason.Failed);
    }

    [Fact]
    public async Task SkipDuringIntro_DropsTheTrackAndAsksLiquidsoapToSkipIt()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var admin = await station.AddMemberAsync(TestStation.OwnerTelegramId, isAdmin: true);
        var track = await station.AddSlottedTrackAsync("Song", 1024, admin, station.WriteMedia("friends/1.mp3"));
        await AddIntroAsync(station, track, station.WriteMedia("intros/1-voice.ogg"), IntroPlacement.BeforeTrack);
        await station.AddSlottedTrackAsync("Next", 2048, filePath: station.WriteMedia("base/n.mp3"));

        var intro = await NextAsync(station);
        await StartedAsync(station, PlayId(intro!));
        var song = await NextAsync(station); // prefetched while the intro plays

        await using (var scope = station.Scope())
        {
            var skip = await scope.ServiceProvider.GetRequiredService<SkipVoteService>().RequestAsync(admin, Ct);
            Assert.Equal(SkipStatus.SkippedByAdmin, skip.Status);
        }

        Assert.Equal(1, station.Playout.Skips);
        Assert.Equal(PlayStartResult.Ended, await StartedAsync(station, PlayId(song!)));
        Assert.EndsWith(":/media/base/n.mp3", await NextAsync(station), StringComparison.Ordinal);
    }

    private static async Task AddIntroAsync(TestStation station, Track track, string path, IntroPlacement placement)
    {
        await using var db = station.CreateContext();
        db.Intros.Add(new Intro { TrackId = track.Id, Kind = IntroKind.Voice, Placement = placement, FilePath = path });
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<string?> NextAsync(TestStation station)
    {
        await using var scope = station.Scope();
        return await scope.ServiceProvider.GetRequiredService<PlayoutService>().NextAsync(Ct);
    }

    private static async Task<PlayStartResult> StartedAsync(TestStation station, long playId)
    {
        await using var scope = station.Scope();
        return await scope.ServiceProvider.GetRequiredService<PlayoutService>().StartedAsync(playId, Ct);
    }

    private static async Task<Play?> CurrentAsync(TestStation station)
    {
        await using var scope = station.Scope();
        return await scope.ServiceProvider.GetRequiredService<PlaylistService>().GetCurrentPlayAsync(Ct);
    }

    private static long PlayId(string request)
    {
        const string key = "play_id=\"";
        var start = request.IndexOf(key, StringComparison.Ordinal) + key.Length;
        var end = request.IndexOf('"', start);
        return long.Parse(request[start..end], System.Globalization.CultureInfo.InvariantCulture);
    }
}
