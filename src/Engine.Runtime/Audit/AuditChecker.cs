using Engine.Runtime.Storage;

namespace Engine.Runtime.Audit;

/// <summary>
/// Checks the whole audit chain. Someone who can rewrite the entire database could also rewrite the entire chain.
/// That is found by comparing it with the copy in the cloud.
/// </summary>
public static class AuditChecker
{
    private const int PageSize = 1_000;

    /// <summary>Goes through every entry of the site.</summary>
    /// <param name="audit">The entries, each with the fingerprint that was saved for it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The first problem, or null if everything is as it was written.</returns>
    public static async Task<AuditProblem?> CheckAsync(IAuditLog audit, CancellationToken cancel)
    {
        var (last, fingerprint) = (0L, AuditEntry.Start);
        while (await audit.ReadAsync(last, PageSize, cancel).ConfigureAwait(false) is { Count: > 0 } page)
        {
            foreach (var entry in page)
            {
                if (entry.Sequence != last + 1) return new AuditProblem(last + 1, "The entry is missing.");

                // Each entry holds the fingerprint before it, so a change shows up at the entry after it.
                if (entry.PreviousFingerprint != fingerprint) return new AuditProblem(Math.Max(last, 1), "The entry was changed.");
                (last, fingerprint) = (entry.Sequence, entry.CalculateFingerprint());
            }
        }

        var (expected, expectedFingerprint) = await audit.ReadEndAsync(cancel).ConfigureAwait(false);
        if (expected != last) return new AuditProblem(last + 1, "The entry is missing.");
        return expectedFingerprint == fingerprint ? null : new AuditProblem(last, "The entry was changed.");
    }
}
