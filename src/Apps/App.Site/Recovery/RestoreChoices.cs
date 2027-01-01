namespace App.Site.Recovery;

/// <summary>Where the records of this computer can come from.</summary>
/// <param name="Start">The ID of this start of the program. Another one means that it started again.</param>
/// <param name="HasOnlineCopy">Whether the online service has them too. They are newer there than in every backup.</param>
/// <param name="Backups">The backups of this computer, the newest first.</param>
public sealed record RestoreChoices(Guid Start, bool HasOnlineCopy, IReadOnlyList<BackupChoice> Backups);

/// <summary>A backup of this computer.</summary>
/// <param name="File">Where it is.</param>
/// <param name="MadeAt">When it was made.</param>
public sealed record BackupChoice(string File, DateTimeOffset MadeAt);
