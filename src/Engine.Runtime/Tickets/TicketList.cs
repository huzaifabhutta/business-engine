using System.Collections.Concurrent;
using Engine.Contracts.Tickets;

namespace Engine.Runtime.Tickets;

/// <summary>Collects the tickets of one module during its turn.</summary>
internal sealed class TicketList : ITicketCollector
{
    private readonly ConcurrentQueue<QueueTicket> _tickets = new();

    /// <summary>What was added until now, in that order.</summary>
    public IReadOnlyList<QueueTicket> Tickets => [.. _tickets];

    /// <inheritdoc/>
    public void Add(QueueTicket ticket) => _tickets.Enqueue(ticket);
}
