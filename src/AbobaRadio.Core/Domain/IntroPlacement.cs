namespace AbobaRadio.Core.Domain;

/// <summary>Where an intro sounds relative to its track (D-016).</summary>
public enum IntroPlacement
{
    /// <summary>Before the track starts. The default.</summary>
    BeforeTrack,

    /// <summary>Over the start of the track with the music ducked.</summary>
    OverTrackStart,
}
