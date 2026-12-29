namespace App.Screens;

/// <summary>What the pages show instead of selling, while the records of this computer are damaged.</summary>
/// <param name="Details">What was found, for support.</param>
/// <param name="NewestBackup">When the newest backup was made, or null if there is none.</param>
/// <param name="BackupFile">Where it is.</param>
/// <param name="HasOnlineCopy">Whether the records were also sent to the cloud.</param>
/// <param name="Program">What people type to start the program on that computer.</param>
public sealed record DamageInfo(string Details, DateTimeOffset? NewestBackup, string? BackupFile, bool HasOnlineCopy, string Program)
{
    /// <summary>The fixed code that every page and program gets as an answer.</summary>
    public const string Code = "database.damaged";
}
