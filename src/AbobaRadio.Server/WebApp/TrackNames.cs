using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.Primitives;

namespace AbobaRadio.Server.WebApp;

/// <summary>Title and artist for uploaded files that come without tags.</summary>
internal static class TrackNames
{
    /// <summary>Splits "Artist - Title.mp3"; without a dash the whole name is the title.</summary>
    public static (string? Artist, string Title) FromFileName(string fileName) => TrackFileNames.Parse(fileName);

    /// <summary>Trimmed form value, or null when it is empty.</summary>
    public static string? Clean(StringValues value)
    {
        var text = value.ToString().Trim();
        return text.Length == 0 ? null : TrackFileNames.Clip(text);
    }
}
