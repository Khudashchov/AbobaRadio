namespace AbobaRadio.Core.Domain;

/// <summary>How the audio got to the bot (D-017).</summary>
public enum TrackOrigin
{
    /// <summary>An audio file sent to the bot or put into the media folder.</summary>
    File,

    /// <summary>A link (YouTube, SoundCloud) downloaded with yt-dlp.</summary>
    Link,
}
