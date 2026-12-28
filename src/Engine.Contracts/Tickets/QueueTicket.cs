using Engine.Contracts.Commands;

namespace Engine.Contracts.Tickets;

/// <summary>Queues a work slip for printing. It is not a receipt and shows no tax. Returns the ticket's ID.</summary>
/// <param name="Destination">A name chosen by the module. The app links it to a printer.</param>
/// <param name="Title">Shown at the top.</param>
/// <param name="Lines">What to do.</param>
public sealed record QueueTicket(string Destination, string Title, IReadOnlyList<TicketLine> Lines) : ICommand<Guid>;
