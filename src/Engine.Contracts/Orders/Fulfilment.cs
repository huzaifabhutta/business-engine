namespace Engine.Contracts.Orders;

/// <summary>How, where and when an order reaches the customer.</summary>
/// <param name="Method">Immediate, pickup or delivery.</param>
/// <param name="ContactId">The customer, if known.</param>
/// <param name="Address">Where to bring it.</param>
/// <param name="PromisedAt">When it was promised.</param>
public sealed record Fulfilment(FulfilmentMethod Method, Guid? ContactId, string? Address, DateTimeOffset? PromisedAt);
