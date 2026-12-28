using Engine.Contracts.Events;

namespace Engine.Runtime.Storage;

/// <summary>Everything that happened, in order.</summary>
public interface IEventLog
{
    /// <summary>What was added in this transaction, in order.</summary>
    IReadOnlyList<EventEnvelope> Added { get; }

    /// <summary>Adds an event with the next number.</summary>
    /// <param name="newEvent">What happened.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The event as it was saved.</returns>
    Task<EventEnvelope> AddAsync(NewEvent newEvent, CancellationToken cancel);

    /// <summary>Finds the number of the newest event.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>This node, and its latest number for the site, or 0.</returns>
    Task<(Guid NodeId, long Sequence)> FindLatestAsync(CancellationToken cancel);

    /// <summary>Reads events of this site and node in order.</summary>
    /// <param name="after">The last number that is already known, or 0.</param>
    /// <param name="limit">The most to read.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The next events.</returns>
    Task<IReadOnlyList<EventEnvelope>> ReadAsync(long after, int limit, CancellationToken cancel);
}
