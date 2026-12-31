namespace Modules.Restaurant.Kitchen;

/// <summary>What one place has to know about one change of an order.</summary>
/// <param name="Number">Counts up at each site.</param>
/// <param name="PlaceId">Where it is shown.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Kind">Whether to make the dishes or to stop.</param>
/// <param name="Guests">Who the food is for. Follows the guests when they move.</param>
/// <param name="WaiterId">Who opened the order, if known.</param>
/// <param name="Lines">The dishes.</param>
/// <param name="SentAt">When it was sent.</param>
/// <param name="DoneAt">When someone at the place finished it.</param>
/// <param name="ServedAt">When the guests got it.</param>
public sealed record KitchenTicket(
    long Number, Guid PlaceId, Guid OrderId, TicketKind Kind, Guests Guests, Guid? WaiterId, IReadOnlyList<TicketLine> Lines,
    DateTimeOffset SentAt, DateTimeOffset? DoneAt, DateTimeOffset? ServedAt = null);
