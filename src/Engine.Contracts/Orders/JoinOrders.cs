using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>Moves everything from one unpaid order into another, for example two orders that become one delivery or one bill.</summary>
/// <param name="IntoOrderId">The order that stays, with its fulfilment and attributes.</param>
/// <param name="IntoVersion">The version of it that the operator saw.</param>
/// <param name="FromOrderId">The order that ends.</param>
/// <param name="FromVersion">The version of it that the operator saw.</param>
/// <remarks>Returns the new version of the order that stays.</remarks>
public sealed record JoinOrders(Guid IntoOrderId, int IntoVersion, Guid FromOrderId, int FromVersion) : ICommand<int>;
