namespace Engine.Core.Health;

/// <summary>What is known about a site and its computer.</summary>
/// <param name="WorkingSince">When the site was set up. What never happened is counted from then.</param>
/// <param name="Computer">What the program saw of its computer, or null if it did not look yet.</param>
/// <param name="IsConnected">Whether the site sends to the cloud at all.</param>
/// <param name="LastSyncAt">When the cloud last confirmed something, or null if it never did.</param>
public sealed record SiteCondition(DateTimeOffset WorkingSince, ComputerCondition? Computer, bool IsConnected, DateTimeOffset? LastSyncAt)
{
    /// <summary>With less free space than this, a few busy weeks could fill the disk.</summary>
    public const long LowDiskSpace = 2L * 1024 * 1024 * 1024;

    /// <summary>The code of a backup that was not made because the records are damaged.</summary>
    public const string DamageCode = "backup.database-damaged";

    private static readonly TimeSpan LongestWithoutSync = TimeSpan.FromHours(24);
    private static readonly TimeSpan LongestWithoutBackup = TimeSpan.FromDays(2);

    /// <summary>Decides what is worth a warning.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The codes of the warnings, the most urgent one first.</returns>
    public IReadOnlyList<string> FindWarnings(DateTimeOffset now)
    {
        var warnings = new List<string>();
        if (Computer is not null)
        {
            if (Computer.BackupProblem == DamageCode) warnings.Add(SiteWarnings.RecordsDamaged);
            if (Computer.FreeBytes < LowDiskSpace) warnings.Add(SiteWarnings.LowDiskSpace);
            if (now - (Computer.LastBackupAt ?? WorkingSince) > LongestWithoutBackup) warnings.Add(SiteWarnings.NoBackup);
        }

        if (IsConnected && now - (LastSyncAt ?? WorkingSince) > LongestWithoutSync) warnings.Add(SiteWarnings.NotSynced);
        return warnings;
    }
}
