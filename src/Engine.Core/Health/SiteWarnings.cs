namespace Engine.Core.Health;

/// <summary>The fixed codes of what the staff of a site should do something about, before it does harm.</summary>
public static class SiteWarnings
{
    /// <summary>The nightly check found damage in the records.</summary>
    public const string RecordsDamaged = "health.records-damaged";

    /// <summary>Another computer has taken the place of this one, so what is sold here is missing there.</summary>
    public const string Replaced = "health.replaced";

    /// <summary>The disk is nearly full.</summary>
    public const string LowDiskSpace = "health.low-disk-space";

    /// <summary>There is no recent backup.</summary>
    public const string NoBackup = "health.no-backup";

    /// <summary>The cloud got nothing for a long time.</summary>
    public const string NotSynced = "health.not-synced";
}
