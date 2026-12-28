using Engine.Runtime.Tickets;

namespace Engine.Runtime.Storage;

/// <summary>The queue of tickets at a site.</summary>
public interface ITicketStore
{
    /// <summary>Adds a ticket, or changes the state of the one with the same ID.</summary>
    /// <param name="ticket">The ticket.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Ticket ticket, CancellationToken cancel);

    /// <summary>Finds a ticket.</summary>
    /// <param name="ticketId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The ticket, or null.</returns>
    Task<Ticket?> FindAsync(Guid ticketId, CancellationToken cancel);

    /// <summary>Reads the tickets that are not printed yet, oldest first.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The queue.</returns>
    Task<IReadOnlyList<Ticket>> ReadWaitingAsync(CancellationToken cancel);
}
