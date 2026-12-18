using AbobaRadio.Core.Domain;

namespace AbobaRadio.Telegram;

internal static class TrackFormat
{
    /// <summary>"Artist — Title", or just the title.</summary>
    public static string Name(Track track) =>
        string.IsNullOrWhiteSpace(track.Artist) ? track.Title : $"{track.Artist} — {track.Title}";
}
