using Engine.Contracts.Queries;

namespace Modules.Restaurant.Kitchen;

/// <summary>
/// Everything that guests still wait for, in all places with a screen: what is being made, and what is finished and was not brought to them. The
/// oldest first.
/// </summary>
public sealed record ListUnservedTickets : IQuery<IReadOnlyList<KitchenTicket>>;
