using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station;
using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AbobaRadio.Tests.Station;

/// <summary>
/// Station services over a migrated temp database and a temp media folder, with fakes for
/// time, randomness, yt-dlp, TTS, Telegram notifications and playout.
/// </summary>
internal sealed class TestStation : IAsyncDisposable
{
    public const long OwnerTelegramId = 1000;

    private readonly TestDatabase _database;
    private readonly ServiceProvider _provider;

    private TestStation(TestDatabase database, string mediaRoot)
    {
        _database = database;
        MediaRoot = mediaRoot;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:DatabasePath"] = "unused.db",
                ["Storage:MediaPath"] = mediaRoot,
                ["Radio:OwnerTelegramId"] = OwnerTelegramId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Radio:StreamUrl"] = "https://radio.test/stream",
                ["Downloader:AllowedHosts:0"] = "youtube.com",
                ["Downloader:AllowedHosts:1"] = "youtu.be",
                ["Downloader:AllowedHosts:2"] = "soundcloud.com",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection(StorageOptions.SectionName));
        services.AddDbContext<RadioDbContext>(o => o.UseSqlite(database.ConnectionString));
        services.AddRadioStation(configuration);

        // Fakes go last so they win over the real registrations.
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton(new Random(42));
        services.AddSingleton<IAudioDownloader>(Downloader);
        services.AddSingleton<ISpeechSynthesizer>(Speech);
        services.AddSingleton<ITrackEvents>(Events);
        services.AddSingleton<IPlayoutControl>(Playout);
        services.AddSingleton<IAudioProbe>(Probe);
        services.RemoveAll<IHostedService>();
        _provider = services.BuildServiceProvider();
    }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    public FakeDownloader Downloader { get; } = new();

    public FakeSpeech Speech { get; } = new();

    public FakeTrackEvents Events { get; } = new();

    public FakePlayout Playout { get; } = new();

    public FakeProbe Probe { get; } = new();

    public string MediaRoot { get; }

    public static async Task<TestStation> CreateAsync(CancellationToken cancellationToken)
    {
        var database = await TestDatabase.CreateAsync(cancellationToken);
        var media = Path.Combine(Path.GetTempPath(), "abobaradio-media-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(media);
        return new TestStation(database, media);
    }

    /// <summary>A fresh scope: services share one context inside it, like one Telegram update.</summary>
    public AsyncServiceScope Scope() => _provider.CreateAsyncScope();

    public RadioDbContext CreateContext() => _database.CreateContext();

    public async Task<Member> AddMemberAsync(long telegramUserId, bool isAdmin = false, string? username = null)
    {
        await using var db = CreateContext();
        var member = new Member
        {
            TelegramUserId = telegramUserId,
            Username = username,
            DisplayName = $"User {telegramUserId}",
            IsAdmin = isAdmin,
            JoinedAt = Time.GetUtcNow().UtcDateTime,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    /// <summary>Writes a small file under the media root and returns its relative path.</summary>
    public string WriteMedia(string relativePath)
    {
        var full = Path.Combine(MediaRoot, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, [1, 2, 3]);
        return relativePath;
    }

    /// <summary>Adds a ready base track with a slot at <paramref name="position"/>.</summary>
    public async Task<Track> AddSlottedTrackAsync(string title, int position, Member? addedBy = null, string? filePath = null)
    {
        await using var db = CreateContext();
        var track = new Track
        {
            Source = addedBy is null ? TrackSource.Base : TrackSource.Friend,
            Origin = TrackOrigin.File,
            State = TrackState.Ready,
            Title = title,
            AddedById = addedBy?.Id,
            AddedAt = Time.GetUtcNow().UtcDateTime,
            FilePath = filePath,
            Slot = new PlaylistSlot { Position = position },
        };
        db.Tracks.Add(track);
        await db.SaveChangesAsync();
        return track;
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _database.DisposeAsync();
        if (Directory.Exists(MediaRoot))
        {
            Directory.Delete(MediaRoot, recursive: true);
        }
    }
}

internal sealed class FakeDownloader : IAudioDownloader
{
    public bool Fail { get; set; }

    public string? Title { get; set; } = "Downloaded song";

    public string? Artist { get; set; } = "Some artist";

    public async Task<DownloadedAudio> DownloadAsync(Uri link, string folder, string fileStem, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new AudioDownloadException("boom");
        }

        var path = Path.Combine(folder, fileStem + ".mp3");
        await File.WriteAllBytesAsync(path, [1, 2, 3], cancellationToken);
        return new DownloadedAudio(path, Title, Artist, 200);
    }
}

internal sealed class FakeSpeech : ISpeechSynthesizer
{
    public bool Fail { get; set; }

    public List<string> Spoken { get; } = [];

    public async Task SynthesizeAsync(string text, Stream destination, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new SpeechSynthesisException("down");
        }

        Spoken.Add(text);
        await destination.WriteAsync("RIFF"u8.ToArray(), cancellationToken);
    }
}

internal sealed class FakeTrackEvents : ITrackEvents
{
    public List<(string Event, int TrackId)> Received { get; } = [];

    public Task TrackReadyAsync(Track track, CancellationToken cancellationToken)
    {
        Received.Add(("ready", track.Id));
        return Task.CompletedTask;
    }

    public Task TrackFailedAsync(Track track, CancellationToken cancellationToken)
    {
        Received.Add(("failed", track.Id));
        return Task.CompletedTask;
    }
}

internal sealed class FakePlayout : IPlayoutControl
{
    public int Skips { get; private set; }

    public Task SkipAsync(CancellationToken cancellationToken)
    {
        Skips++;
        return Task.CompletedTask;
    }
}

internal sealed class FakeProbe : IAudioProbe
{
    public Dictionary<string, AudioFileTags> Tags { get; } = new(StringComparer.Ordinal);

    public Task<AudioFileTags> ProbeAsync(string fullPath, CancellationToken cancellationToken) =>
        Task.FromResult(Tags.GetValueOrDefault(Path.GetFileName(fullPath), new AudioFileTags(null, null, 123_000)));
}
