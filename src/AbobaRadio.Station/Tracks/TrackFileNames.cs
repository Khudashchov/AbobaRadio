namespace AbobaRadio.Station.Tracks;

/// <summary>Title and artist from a file name, for files that come without tags.</summary>
public static class TrackFileNames
{
    public const int MaxLength = 200;

    /// <summary>Splits "Artist - Title.mp3"; without a dash the whole name is the title.</summary>
    public static (string? Artist, string Title) Parse(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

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

    public static string Clip(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Length <= MaxLength ? value : value[..MaxLength];
    }
}
