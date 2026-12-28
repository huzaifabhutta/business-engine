using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>Places an order. Returns its ID.</summary>
/// <param name="Order">The order to place.</param>
public sealed record PlaceOrder(OrderDraft Order) : ICommand<Guid>;
