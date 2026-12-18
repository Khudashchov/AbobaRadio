namespace AbobaRadio.Core.Domain;

/// <summary>Which part of the playlist a track belongs to (D-014).</summary>
public enum TrackSource
{
    /// <summary>The author's base set.</summary>
    Base,

    /// <summary>Added by a member through the bot; archived after two weeks.</summary>
    Friend,

    /// <summary>US chart track, refreshed every two days (source: O-10).</summary>
    Chart,
}
