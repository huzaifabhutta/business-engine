namespace Engine.Runtime.Audit;

/// <summary>What to find in the log of a site.</summary>
/// <param name="From">The first moment.</param>
/// <param name="Until">The first moment after it.</param>
/// <param name="UserId">Only what this person did, or null.</param>
/// <param name="Actions">Only these, or all when it is empty.</param>
/// <param name="Hidden">Never these.</param>
/// <param name="Before">Only entries that are older than this one, or null.</param>
public sealed record AuditSearch(
    DateTimeOffset From, DateTimeOffset Until, Guid? UserId, IReadOnlyList<string> Actions, IReadOnlyList<string> Hidden, AuditPosition? Before);
