namespace Engine.Contracts.Orders;

/// <summary>An order from the internet that nobody answered yet.</summary>
/// <param name="Content">What the customer wants.</param>
/// <param name="HasSender">Whether it came from the same phone or computer as the new one.</param>
public sealed record WaitingOrder(OrderDraft Content, bool HasSender);
