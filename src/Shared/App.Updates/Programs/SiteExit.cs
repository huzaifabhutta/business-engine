namespace App.Updates.Programs;

/// <summary>What the system tells the launcher when it ends.</summary>
public static class SiteExit
{
    /// <summary>It was asked to stop, or it did what was asked.</summary>
    public const int Done = 0;

    /// <summary>It could not go on.</summary>
    public const int Failed = 1;

    /// <summary>A new version is ready, the backup is made, and nobody works.</summary>
    public const int InstallUpdate = 10;
}
