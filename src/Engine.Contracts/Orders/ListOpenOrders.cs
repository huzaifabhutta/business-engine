using Engine.Contracts.Queries;

namespace Engine.Contracts.Orders;

/// <summary>All orders of the site that are not paid yet, the oldest first.</summary>
public sealed record ListOpenOrders : IQuery<IReadOnlyList<OrderInfo>>;
