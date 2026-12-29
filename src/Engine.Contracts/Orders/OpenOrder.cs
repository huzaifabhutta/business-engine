namespace Engine.Contracts.Orders;

/// <summary>An open order, as a module sees it that decides about a request.</summary>
/// <param name="Content">What was ordered.</param>
/// <param name="HasSender">Whether the staff accepted a request for it from the phone or computer that asks now.</param>
public sealed record OpenOrder(OrderDraft Content, bool HasSender);
