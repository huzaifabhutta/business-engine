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

    /// <summary>The licence ends within a week, because it was not renewed or not paid.</summary>
    public const string LicenceEnding = "health.licence-ending";

    /// <summary>The licence has ended. Only what is open can still be finished.</summary>
    public const string LicenceEnded = "health.licence-ended";

    /// <summary>There is no licence for this computer.</summary>
    public const string LicenceMissing = "health.licence-missing";
}
