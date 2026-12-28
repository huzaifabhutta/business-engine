using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>
/// Moves lines, or parts of them, into a new order, so that they can be paid or delivered by themselves. The prices stay as they
/// were, and both orders together cost exactly what the order cost before. Returns the new version of the first order.
/// </summary>
/// <param name="OrderId">The order that is split.</param>
/// <param name="BasedOn">The version of it that the operator saw.</param>
/// <param name="NewOrderId">The ID of the new order. It gets the same channel, fulfilment and attributes.</param>
/// <param name="Lines">What leaves. Something must stay.</param>
public sealed record SplitOrder(Guid OrderId, int BasedOn, Guid NewOrderId, IReadOnlyList<SplitLine> Lines) : ICommand<int>;
