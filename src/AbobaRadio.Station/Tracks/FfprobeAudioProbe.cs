using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using AbobaRadio.Station.Playout;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Tracks;

/// <summary>Runs <c>ffprobe</c> (shipped with ffmpeg in the bot image) for tags and duration.</summary>
public sealed partial class FfprobeAudioProbe(IOptions<PlayoutOptions> options, ILogger<FfprobeAudioProbe> logger) : IAudioProbe
{
    private static readonly AudioFileTags Unknown = new(null, null, null);

    public async Task<AudioFileTags> ProbeAsync(string fullPath, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(options.Value.FfprobePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[] { "-v", "quiet", "-print_format", "json", "-show_format", "--", fullPath })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            LogProbeUnavailable(ex);
            return Unknown;
        }

        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        _ = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            return Unknown;
        }

        return process.ExitCode == 0 ? Parse(await output) : Unknown;
    }

    /// <summary>Reads <c>format.duration</c> and the title / artist tags (any letter case).</summary>
    internal static AudioFileTags Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("format", out var format))
            {
                return Unknown;
            }

            int? duration = null;
            if (format.TryGetProperty("duration", out var d)
                && double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
            {
                duration = (int)Math.Round(seconds * 1000);
            }

            string? title = null, artist = null;
            if (format.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Object)
            {
                foreach (var tag in tags.EnumerateObject())
                {
                    var value = tag.Value.ValueKind == JsonValueKind.String ? tag.Value.GetString()?.Trim() : null;
                    if (string.IsNullOrEmpty(value))
                    {
                        continue;
                    }

                    if (tag.Name.Equals("title", StringComparison.OrdinalIgnoreCase))
                    {
                        title = value;
                    }
                    else if (tag.Name.Equals("artist", StringComparison.OrdinalIgnoreCase))
                    {
                        artist = value;
                    }
                }
            }

            return new AudioFileTags(title, artist, duration);
        }
        catch (JsonException)
        {
            return Unknown;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "ffprobe is not available; tags and durations stay unknown")]
    private partial void LogProbeUnavailable(Exception exception);
}
