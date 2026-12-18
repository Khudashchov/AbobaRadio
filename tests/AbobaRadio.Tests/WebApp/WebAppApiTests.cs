using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.WebApp;

public sealed class WebAppApiTests
{
    private const long FriendId = 2000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpClient ClientFor(RadioServerFactory factory, long telegramId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("tma", InitDataSigner.Sign(telegramId, DateTimeOffset.UtcNow));
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("error").GetString()!;

    private static MultipartFormDataContent AudioForm(string fileName, string? title = null, string contentType = "audio/mpeg")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent([1, 2, 3, 4]);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(file, "file", fileName);
        if (title is not null)
        {
            form.Add(new StringContent(title), "title");
        }

        return form;
    }

    private static async Task<int> AddBaseTracksAsync(RadioServerFactory factory, int count)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RadioDbContext>();
        for (var i = 1; i <= count; i++)
        {
            db.Tracks.Add(new Track
            {
                Title = $"Base {i}",
                Source = TrackSource.Base,
                Origin = TrackOrigin.File,
                State = TrackState.Ready,
                FilePath = $"base/{i}.mp3",
                Slot = new PlaylistSlot { Position = i * PlaylistSlot.PositionStep },
            });
        }

        await db.SaveChangesAsync(Ct);
        return await db.Tracks.Where(t => t.Title == "Base 1").Select(t => t.Id).SingleAsync(Ct);
    }

    [Fact]
    public async Task Api_WithoutSignature_Returns401()
    {
        await using var factory = new RadioServerFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("tma", "user=%7B%7D&hash=00");

        var response = await client.GetAsync(new Uri("/api/me", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("unauthorized", await ErrorAsync(response));
    }

    [Fact]
    public async Task Page_IsServedUnderApp()
    {
        await using var factory = new RadioServerFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/app/", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("telegram-web-app.js", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Me_RegistersMemberAndGivesStreamLink()
    {
        await using var factory = new RadioServerFactory();
        using var owner = ClientFor(factory, RadioServerFactory.OwnerTelegramId);
        using var friend = ClientFor(factory, FriendId);

        var me = await JsonAsync(await owner.GetAsync(new Uri("/api/me", UriKind.Relative), Ct));
        var friendMe = await JsonAsync(await friend.GetAsync(new Uri("/api/me", UriKind.Relative), Ct));

        Assert.True(me.GetProperty("isOwner").GetBoolean());
        Assert.True(me.GetProperty("isAdmin").GetBoolean());
        Assert.StartsWith("https://radio.test/stream?token=", me.GetProperty("streamLink").GetString(), StringComparison.Ordinal);
        Assert.False(friendMe.GetProperty("isAdmin").GetBoolean());

        var rotated = await JsonAsync(await friend.PostAsync(new Uri("/api/stream-link", UriKind.Relative), null, Ct));
        Assert.NotEqual(friendMe.GetProperty("streamLink").GetString(), rotated.GetProperty("streamLink").GetString());
    }

    [Fact]
    public async Task UploadFile_WithTextIntro_GoesIntoQueueAndMyTracks()
    {
        await using var factory = new RadioServerFactory();
        using var client = ClientFor(factory, FriendId);

        var track = await JsonAsync(await client.PostAsync(new Uri("/api/tracks/file", UriKind.Relative), AudioForm("Океан Ельзи - Без бою.mp3"), Ct));
        var id = track.GetProperty("id").GetInt32();
        Assert.Equal("Без бою", track.GetProperty("title").GetString());
        Assert.Equal("Океан Ельзи", track.GetProperty("artist").GetString());
        Assert.Equal("Ready", track.GetProperty("state").GetString());
        Assert.True(File.Exists(Path.Combine(factory.MediaRoot, "friends", $"{id}.mp3")));

        var withIntro = await JsonAsync(await client.PutAsJsonAsync(
            new Uri($"/api/tracks/{id}/intro/text", UriKind.Relative),
            new { text = "Йоу, банда!", placement = "OverTrackStart" },
            Ct));
        Assert.Equal("Tts", withIntro.GetProperty("intro").GetProperty("kind").GetString());
        Assert.Equal("OverTrackStart", withIntro.GetProperty("intro").GetProperty("placement").GetString());
        Assert.True(withIntro.GetProperty("intro").GetProperty("hasAudio").GetBoolean());
        Assert.Contains("Йоу, банда!", factory.Speech.Spoken);

        var state = await JsonAsync(await client.GetAsync(new Uri("/api/state", UriKind.Relative), Ct));
        Assert.Equal(1, state.GetProperty("upcomingCount").GetInt32());
        Assert.True(state.GetProperty("upcoming")[0].GetProperty("mine").GetBoolean());

        var mine = await JsonAsync(await client.GetAsync(new Uri("/api/tracks/mine", UriKind.Relative), Ct));
        Assert.Equal(id, mine[0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task UploadFile_NotAudio_IsRejected()
    {
        await using var factory = new RadioServerFactory();
        using var client = ClientFor(factory, FriendId);

        var response = await client.PostAsync(new Uri("/api/tracks/file", UriKind.Relative), AudioForm("notes.txt", contentType: "text/plain"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("notAudio", await ErrorAsync(response));
    }

    [Fact]
    public async Task VoiceIntro_FromBrowserRecording_IsSavedWithItsFormat()
    {
        await using var factory = new RadioServerFactory();
        using var client = ClientFor(factory, FriendId);
        var track = await JsonAsync(await client.PostAsync(new Uri("/api/tracks/file", UriKind.Relative), AudioForm("song.mp3", title: "Song"), Ct));
        var id = track.GetProperty("id").GetInt32();

        using var form = AudioForm("blob", contentType: "audio/webm;codecs=opus");
        form.Add(new StringContent("OverTrackStart"), "placement");
        var saved = await JsonAsync(await client.PutAsync(new Uri($"/api/tracks/{id}/intro/voice", UriKind.Relative), form, Ct));

        Assert.Equal("Voice", saved.GetProperty("intro").GetProperty("kind").GetString());
        Assert.Equal("OverTrackStart", saved.GetProperty("intro").GetProperty("placement").GetString());
        Assert.True(File.Exists(Path.Combine(factory.MediaRoot, "intros", $"{id}-voice.webm")));
    }

    [Fact]
    public async Task Link_FromUnknownHost_IsRejected_AndAllowedLinkIsDownloaded()
    {
        await using var factory = new RadioServerFactory();
        using var client = ClientFor(factory, FriendId);

        var bad = await client.PostAsJsonAsync(new Uri("/api/tracks/link", UriKind.Relative), new { url = "https://example.com/song" }, Ct);
        Assert.Equal("hostNotAllowed", await ErrorAsync(bad));

        var queued = await JsonAsync(await client.PostAsJsonAsync(new Uri("/api/tracks/link", UriKind.Relative), new { url = "https://youtu.be/abc" }, Ct));
        Assert.Equal("Pending", queued.GetProperty("state").GetString());

        // The background worker downloads it with the fake downloader.
        var id = queued.GetProperty("id").GetInt32();
        for (var i = 0; i < 50 && !factory.Events.Received.Contains(("ready", id)); i++)
        {
            await Task.Delay(100, Ct);
        }

        Assert.Contains(("ready", id), factory.Events.Received);
    }

    [Fact]
    public async Task Queue_OnlyAdminsMoveAndShuffle_AndOnlyTheOwnerManagesAdmins()
    {
        await using var factory = new RadioServerFactory();
        using var owner = ClientFor(factory, RadioServerFactory.OwnerTelegramId);
        using var friend = ClientFor(factory, FriendId);
        await JsonAsync(await friend.GetAsync(new Uri("/api/me", UriKind.Relative), Ct));
        var first = await AddBaseTracksAsync(factory, 3);

        var denied = await friend.PostAsJsonAsync(new Uri($"/api/queue/{first}/move", UriKind.Relative), new { place = 3 }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await friend.PostAsync(new Uri("/api/queue/shuffle", UriKind.Relative), null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await friend.GetAsync(new Uri("/api/members", UriKind.Relative), Ct)).StatusCode);

        var moved = await owner.PostAsJsonAsync(new Uri($"/api/queue/{first}/move", UriKind.Relative), new { place = 3 }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        var state = await JsonAsync(await owner.GetAsync(new Uri("/api/state", UriKind.Relative), Ct));
        Assert.Equal(first, state.GetProperty("upcoming")[2].GetProperty("id").GetInt32());

        var promoted = await owner.PutAsJsonAsync(new Uri($"/api/members/{FriendId}/admin", UriKind.Relative), new { isAdmin = true }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, promoted.StatusCode);
        var members = await JsonAsync(await owner.GetAsync(new Uri("/api/members", UriKind.Relative), Ct));
        Assert.Contains(members.EnumerateArray(), m => m.GetProperty("telegramId").GetInt64() == FriendId && m.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await friend.PostAsync(new Uri("/api/queue/shuffle", UriKind.Relative), null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Skip_VotesUntilHalfOfListeners_AdminSkipsAtOnce()
    {
        await using var factory = new RadioServerFactory();
        using var owner = ClientFor(factory, RadioServerFactory.OwnerTelegramId);
        using var friend = ClientFor(factory, FriendId);
        await AddBaseTracksAsync(factory, 2);

        var nothing = await JsonAsync(await friend.PostAsync(new Uri("/api/skip", UriKind.Relative), null, Ct));
        Assert.Equal("nothingPlaying", nothing.GetProperty("status").GetString());

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AbobaRadio.Station.Playlist.PlaylistService>().AdvanceAsync(Ct);
        }

        var state = await JsonAsync(await friend.GetAsync(new Uri("/api/state", UriKind.Relative), Ct));
        Assert.Equal("Base 1", state.GetProperty("now").GetProperty("track").GetProperty("title").GetString());
        Assert.False(state.GetProperty("skip").GetProperty("voted").GetBoolean());

        // Nobody listens through Icecast here, so one vote is enough (D-026).
        var vote = await JsonAsync(await friend.PostAsync(new Uri("/api/skip", UriKind.Relative), null, Ct));
        Assert.Equal("skippedByVote", vote.GetProperty("status").GetString());

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AbobaRadio.Station.Playlist.PlaylistService>().AdvanceAsync(Ct);
        }

        var admin = await JsonAsync(await owner.PostAsync(new Uri("/api/skip", UriKind.Relative), null, Ct));
        Assert.Equal("skippedByAdmin", admin.GetProperty("status").GetString());
    }

    [Fact]
    public async Task RemoveTrack_OnlyByAuthorOrAdmin()
    {
        await using var factory = new RadioServerFactory();
        using var author = ClientFor(factory, FriendId);
        using var other = ClientFor(factory, 3000);
        var track = await JsonAsync(await author.PostAsync(new Uri("/api/tracks/file", UriKind.Relative), AudioForm("song.mp3"), Ct));
        var uri = new Uri($"/api/tracks/{track.GetProperty("id").GetInt32()}", UriKind.Relative);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync(uri, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await author.DeleteAsync(uri, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await author.DeleteAsync(uri, Ct)).StatusCode);
    }

    [Fact]
    public async Task Stats_ReturnWeekAndAllTime()
    {
        await using var factory = new RadioServerFactory();
        using var client = ClientFor(factory, FriendId);

        var stats = await JsonAsync(await client.GetAsync(new Uri("/api/stats", UriKind.Relative), Ct));

        Assert.Equal(JsonValueKind.Array, stats.GetProperty("week").ValueKind);
        Assert.Equal(JsonValueKind.Array, stats.GetProperty("allTime").ValueKind);
    }
}
