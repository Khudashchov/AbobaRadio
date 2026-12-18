namespace AbobaRadio.Core.Configuration;

/// <summary>Folder names inside the media root, shared with Liquidsoap.</summary>
public static class MediaLayout
{
    /// <summary>The author's base library (D-014), played in shuffle.</summary>
    public const string BaseFolder = "base";

    /// <summary>Tracks added by members through the bot (D-017).</summary>
    public const string FriendsFolder = "friends";

    /// <summary>Intro audio: members' voice messages and rendered host speech (D-016).</summary>
    public const string IntrosFolder = "intros";
}
