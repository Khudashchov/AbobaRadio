namespace AbobaRadio.Core.Domain;

/// <summary>Lifecycle of a track.</summary>
public enum TrackState
{
    /// <summary>Waiting for the audio to be downloaded or converted.</summary>
    Pending,

    /// <summary>Audio is on disk; the track is in rotation.</summary>
    Ready,

    /// <summary>Download or conversion failed.</summary>
    Failed,

    /// <summary>Out of rotation but kept (friends' tracks after two weeks, old chart tracks).</summary>
    Archived,

    /// <summary>Deleted by its owner or an admin; kept only for play history.</summary>
    Removed,
}
