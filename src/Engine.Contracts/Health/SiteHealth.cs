namespace Engine.Contracts.Health;

/// <summary>The answer to <see cref="ReadHealth"/>.</summary>
/// <param name="Warnings">The codes of what someone should do something about, the most urgent first. Usually nothing.</param>
/// <param name="BackupProblem">The code of why the last backup failed, for support, or null.</param>
public sealed record SiteHealth(IReadOnlyList<string> Warnings, string? BackupProblem)
{
    /// <summary>Until when the licence of the main computer is valid, or null if it needs none or has none.</summary>
    public DateTimeOffset? LicensedUntil { get; init; }
}
