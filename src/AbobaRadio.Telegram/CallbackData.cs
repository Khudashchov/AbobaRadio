using System.Globalization;

namespace AbobaRadio.Telegram;

/// <summary>Inline button payloads: <c>action:trackId</c> (Telegram allows up to 64 bytes).</summary>
public static class CallbackData
{
    public const string IntroVoice = "iv";
    public const string IntroText = "it";
    public const string IntroNone = "in";
    public const string PlaceBefore = "pb";
    public const string PlaceOver = "po";
    public const string Delete = "del";
    public const string Skip = "skip";

    public static string Build(string action, int trackId) =>
        string.Create(CultureInfo.InvariantCulture, $"{action}:{trackId}");

    public static (string Action, int TrackId) Parse(string? data)
    {
        if (string.IsNullOrEmpty(data))
        {
            return (string.Empty, 0);
        }

        var parts = data.Split(':', 2);
        var trackId = parts.Length == 2 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
        return (parts[0], trackId);
    }
}
