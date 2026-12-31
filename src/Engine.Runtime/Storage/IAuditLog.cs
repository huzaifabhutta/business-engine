using Engine.Contracts.Commands;
using Engine.Runtime.Audit;

namespace Engine.Runtime.Storage;

/// <summary>Who did what, and when. Entries form a chain, so a change to an old one can be found.</summary>
public interface IAuditLog
{
    /// <summary>How many entries this transaction added.</summary>
    int AddedCount { get; }

    /// <summary>Adds an entry at the end of the chain.</summary>
    /// <param name="context">Who did it, and where.</param>
    /// <param name="action">For example "sale.completed".</param>
    /// <param name="subjectId">What it was done to.</param>
    /// <param name="details">What changed. Never a PIN, a password or a key.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(CommandContext context, string action, Guid? subjectId, object details, CancellationToken cancel);

    /// <summary>Reads entries of this site and node in order.</summary>
    /// <param name="after">The last number that is already known, or 0.</param>
    /// <param name="limit">The most to read.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The next entries.</returns>
    Task<IReadOnlyList<AuditEntry>> ReadAsync(long after, int limit, CancellationToken cancel);

    /// <summary>Finds entries of this site, whichever computer wrote them.</summary>
    /// <param name="search">What to find.</param>
    /// <param name="limit">The most to read.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The entries, the newest first.</returns>
    Task<IReadOnlyList<AuditEntry>> SearchAsync(AuditSearch search, int limit, CancellationToken cancel);

    /// <summary>Tells where the chain should end.</summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The last number that was given out, and the fingerprint of that entry.</returns>
    Task<(long Sequence, string Fingerprint)> ReadEndAsync(CancellationToken cancel);
}
