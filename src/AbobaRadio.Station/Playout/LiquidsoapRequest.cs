using System.Globalization;
using System.Text;

namespace AbobaRadio.Station.Playout;

/// <summary>
/// Builds the request string Liquidsoap resolves: <c>annotate:key="value",...:/media/path</c>.
/// The metadata reaches Icecast (title, artist) and the Liquidsoap script (kind, play id, over-intro).
/// </summary>
public static class LiquidsoapRequest
{
    public const string KindIntro = "intro";
    public const string KindTrack = "track";

    public static string Annotate(string path, IEnumerable<KeyValuePair<string, string?>> metadata)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(metadata);

        var pairs = metadata
            .Where(m => !string.IsNullOrEmpty(m.Value))
            .Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Key}=\"{Escape(m.Value!)}\""));
        var builder = new StringBuilder("annotate:");
        builder.AppendJoin(',', pairs);
        builder.Append(':').Append(path);
        return builder.ToString();
    }

    /// <summary>Quotes, backslashes and line breaks would break the annotate syntax.</summary>
    private static string Escape(string value) =>
        value.Replace('\\', '/').Replace('"', '\'').Replace('\r', ' ').Replace('\n', ' ');
}
