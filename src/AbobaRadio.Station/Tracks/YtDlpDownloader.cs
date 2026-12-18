using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Tracks;

/// <summary>Runs yt-dlp (with ffmpeg) to extract MP3 audio from a link (D-017).</summary>
public sealed class YtDlpDownloader(IOptions<DownloaderOptions> options) : IAudioDownloader
{
    // Printed once the file is in place: a JSON object with the fields the bot needs.
    private const string InfoTemplate = "after_move:%(.{title,track,artist,creator,uploader,duration,filepath})j";

    public async Task<DownloadedAudio> DownloadAsync(Uri link, string folder, string fileStem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(link);

        var settings = options.Value;
        var start = new ProcessStartInfo(settings.YtDlpPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in BuildArguments(link, folder, fileStem, settings.MaxDurationMinutes))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new AudioDownloadException("yt-dlp is not installed.", ex);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var output = await stdout;
        var errors = await stderr;
        if (process.ExitCode != 0)
        {
            throw new AudioDownloadException($"yt-dlp exited with {process.ExitCode}: {LastLine(errors)}");
        }

        return ParseInfo(output)
            ?? throw new AudioDownloadException("Nothing was downloaded (too long, a playlist or not audio).");
    }

    internal static IReadOnlyList<string> BuildArguments(Uri link, string folder, string fileStem, int maxDurationMinutes) =>
    [
        "--no-playlist",
        "--no-progress",
        "--quiet",
        "--no-warnings",
        "--match-filter", string.Create(CultureInfo.InvariantCulture, $"duration <= {maxDurationMinutes * 60} & !is_live"),
        "--extract-audio",
        "--audio-format", "mp3",
        "--audio-quality", "2",
        "--output", Path.Combine(folder, fileStem + ".%(ext)s"),
        "--print", InfoTemplate,
        "--",
        link.AbsoluteUri,
    ];

    /// <summary>Reads the JSON line printed by <see cref="InfoTemplate"/>; null when nothing was saved.</summary>
    internal static DownloadedAudio? ParseInfo(string output)
    {
        var line = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault(l => l.StartsWith('{'));
        if (line is null)
        {
            return null;
        }

        using var json = JsonDocument.Parse(line);
        var root = json.RootElement;
        var path = Text(root, "filepath");
        if (path is null)
        {
            return null;
        }

        var duration = root.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number
            ? (int?)Math.Round(d.GetDouble())
            : null;

        return new DownloadedAudio(
            path,
            Text(root, "track") ?? Text(root, "title"),
            Text(root, "artist") ?? Text(root, "creator") ?? Text(root, "uploader"),
            duration);
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "no output";
}
