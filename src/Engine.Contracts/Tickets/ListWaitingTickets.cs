using Engine.Contracts.Queries;

namespace Engine.Contracts.Tickets;

/// <summary>The tickets that were not printed yet, the oldest first.</summary>
/// <param name="Destination">Only those for this place, or null for all.</param>
public sealed record ListWaitingTickets(string? Destination) : IQuery<IReadOnlyList<TicketInfo>>;
