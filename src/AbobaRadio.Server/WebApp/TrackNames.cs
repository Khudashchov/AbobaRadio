using Microsoft.Extensions.Primitives;

namespace AbobaRadio.Server.WebApp;

/// <summary>Title and artist for uploaded files that come without tags.</summary>
internal static class TrackNames
{
    private const int MaxLength = 200;

    /// <summary>Splits "Artist - Title.mp3"; without a dash the whole name is the title.</summary>
    public static (string? Artist, string Title) FromFileName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Trim();
        if (name.Length == 0)
        {
            name = "Track";
        }

        var dash = name.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0 && dash < name.Length - 3)
        {
            return (Clip(name[..dash].Trim()), Clip(name[(dash + 3)..].Trim()));
        }

        return (null, Clip(name));
    }

    /// <summary>Trimmed form value, or null when it is empty.</summary>
    public static string? Clean(StringValues value)
    {
        var text = value.ToString().Trim();
        return text.Length == 0 ? null : Clip(text);
    }

    private static string Clip(string value) => value.Length <= MaxLength ? value : value[..MaxLength];
}
