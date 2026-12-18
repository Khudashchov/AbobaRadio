namespace AbobaRadio.Station.Tracks;

/// <summary>Tags and duration read from an audio file; any of them may be unknown.</summary>
public sealed record AudioFileTags(string? Title, string? Artist, int? DurationMs);

/// <summary>Reads tags and duration of an audio file (ffprobe).</summary>
public interface IAudioProbe
{
    /// <summary>What the file says about itself; all fields null when it cannot be read.</summary>
    public Task<AudioFileTags> ProbeAsync(string fullPath, CancellationToken cancellationToken);
}
