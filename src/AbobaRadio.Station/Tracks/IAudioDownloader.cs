namespace AbobaRadio.Station.Tracks;

/// <summary>Audio fetched by link, with what the site says about it.</summary>
public sealed record DownloadedAudio(string FilePath, string? Title, string? Artist, int? DurationSeconds);

/// <summary>Downloads the audio behind a link (D-017).</summary>
public interface IAudioDownloader
{
    /// <summary>Saves the audio as <c>{fileStem}.mp3</c> in <paramref name="folder"/>.</summary>
    /// <exception cref="AudioDownloadException">The link could not be downloaded.</exception>
    public Task<DownloadedAudio> DownloadAsync(Uri link, string folder, string fileStem, CancellationToken cancellationToken);
}

public sealed class AudioDownloadException : Exception
{
    public AudioDownloadException()
    {
    }

    public AudioDownloadException(string message)
        : base(message)
    {
    }

    public AudioDownloadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
