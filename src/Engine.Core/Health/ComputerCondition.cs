namespace Engine.Core.Health;

/// <summary>What the program saw of its computer.</summary>
/// <param name="ProgramVersion">Which version runs there.</param>
/// <param name="FreeBytes">The free space on the disk of the records, or null if nobody knows.</param>
/// <param name="LastBackupAt">When the newest backup was made, or null if there is none.</param>
/// <param name="BackupProblem">The code of why the last try failed, or null if it did not.</param>
/// <param name="ErrorCount">How many errors the program wrote down in the last 24 hours.</param>
public sealed record ComputerCondition(string ProgramVersion, long? FreeBytes, DateTimeOffset? LastBackupAt, string? BackupProblem, long ErrorCount);
