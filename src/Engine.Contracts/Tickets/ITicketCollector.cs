namespace Engine.Contracts.Tickets;

/// <summary>
/// Takes work slips from a module. They are saved together with the change that caused them, or not at all. In a query they
/// are not saved, because a query changes nothing.
/// </summary>
public interface ITicketCollector
{
    /// <summary>Adds a slip.</summary>
    /// <param name="ticket">Where it goes and what it says.</param>
    void Add(QueueTicket ticket);
}
