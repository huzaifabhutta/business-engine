using Engine.Contracts.Queries;

namespace Modules.Restaurant.Kitchen;

/// <summary>The open tickets of a place, the oldest first, and then those that were finished last, the newest first.</summary>
/// <param name="PlaceId">The place.</param>
public sealed record ListKitchenTickets(Guid PlaceId) : IQuery<IReadOnlyList<KitchenTicket>>;
