namespace AbobaRadio.Core.Localization;

/// <summary>
/// What the synthesized host says on air (D-027): Ukrainian with casual surzhyk and slang.
/// The stream is shared, so the host always speaks this one language (D-020).
/// </summary>
public static class HostLines
{
    // {0} = artist and title, {1} = who added the track.
    private static readonly string[] FriendAnnouncements =
    [
        "Йоу, банда! Зара на хвилі {0}. Трек закинув {1}, респект.",
        "Так, народ, не перемикаємось! Далі {0}. Це подгон від {1}, кайфуйте.",
        "Шо, погнали? {0}, замовив {1}. Врубаємо на всю!",
        "Ало-ало, Абоба Радіо на звʼязку. Ловіть {0}, від {1} з любовʼю.",
        "Ну шо, пацани й дівчата, {1} каже, шо це база. Слухаєм: {0}.",
    ];

    // {0} = artist and title.
    private static readonly string[] StationAnnouncements =
    [
        "А зара з нашої колекції: {0}. Чілимо.",
        "Абоба Радіо, тіки годнота. На черзі {0}.",
        "Не скучаєм, народ. Грає {0}.",
    ];

    /// <summary>
    /// The line the host says before a track that has no intro of its own (D-016).
    /// </summary>
    /// <param name="title">Track title.</param>
    /// <param name="artist">Artist, if known.</param>
    /// <param name="addedBy">Display name of the member who added it; null for the station's own tracks.</param>
    /// <param name="pick">Chooses a template: given the template count, returns an index.</param>
    public static string Announce(string title, string? artist, string? addedBy, Func<int, int> pick)
    {
        ArgumentNullException.ThrowIfNull(pick);

        var song = string.IsNullOrWhiteSpace(artist) ? $"«{title}»" : $"{artist}, «{title}»";
        if (string.IsNullOrWhiteSpace(addedBy))
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                StationAnnouncements[pick(StationAnnouncements.Length)],
                song);
        }

        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            FriendAnnouncements[pick(FriendAnnouncements.Length)],
            song,
            addedBy);
    }
}
