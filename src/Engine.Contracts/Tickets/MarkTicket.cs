using Engine.Contracts.Commands;

namespace Engine.Contracts.Tickets;

/// <summary>Tells the engine what happened to a ticket at the printer. Returns its new state.</summary>
/// <param name="TicketId">The ticket.</param>
/// <param name="State">What happened.</param>
public sealed record MarkTicket(Guid TicketId, TicketState State) : ICommand<TicketState>;
