using Engine.Contracts.Tickets;

namespace Engine.Runtime.Tickets;

/// <summary>A work slip for a named destination. It is not a receipt.</summary>
/// <param name="TicketId">Its ID.</param>
/// <param name="Content">Where it goes and what it says.</param>
/// <param name="State">How far it is.</param>
/// <param name="QueuedAt">When it was made.</param>
/// <param name="UserId">Who made it.</param>
public sealed record Ticket(Guid TicketId, QueueTicket Content, TicketState State, DateTimeOffset QueuedAt, Guid UserId)
{
    /// <summary>Whether it must say that it may be a second copy.</summary>
    public bool IsReprint => State == TicketState.MayHavePrinted;
}
