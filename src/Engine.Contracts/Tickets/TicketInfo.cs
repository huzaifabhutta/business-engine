namespace Engine.Contracts.Tickets;

/// <summary>A ticket as screens see it.</summary>
/// <param name="TicketId">Its ID.</param>
/// <param name="Content">What is on it.</param>
/// <param name="State">Whether it was printed.</param>
/// <param name="QueuedAt">Since when it waits.</param>
public sealed record TicketInfo(Guid TicketId, QueueTicket Content, TicketState State, DateTimeOffset QueuedAt);
