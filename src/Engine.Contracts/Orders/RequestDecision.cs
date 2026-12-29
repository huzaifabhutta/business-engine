namespace Engine.Contracts.Orders;

/// <summary>Where a request belongs.</summary>
/// <param name="OrderId">The open order that it adds to, or null if it stays an order of its own.</param>
/// <param name="GoesAhead">
/// Whether it needs no answer of the staff. That only counts if they accepted a request for the same open order from the same sender before.
/// </param>
public sealed record RequestDecision(Guid? OrderId, bool GoesAhead);
