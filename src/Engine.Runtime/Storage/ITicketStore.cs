using Engine.Contracts.Tickets;
using Engine.Runtime.Tickets;

namespace Engine.Runtime.Storage;

/// <summary>The queue of tickets at a site.</summary>
public interface ITicketStore
{
    /// <summary>Adds a new ticket that waits for its printer.</summary>
    /// <param name="content">Where it goes and what it says.</param>
    /// <param name="queuedAt">The time of the engine.</param>
    /// <param name="userId">Who made it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The ticket with its new ID.</returns>
    Task<Ticket> AddAsync(QueueTicket content, DateTimeOffset queuedAt, Guid userId, CancellationToken cancel);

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
