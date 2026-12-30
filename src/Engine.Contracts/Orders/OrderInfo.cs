namespace Engine.Contracts.Orders;

/// <summary>An order as screens see it.</summary>
/// <param name="Content">What was ordered.</param>
/// <param name="Status">How far it is.</param>
/// <param name="CashHolderId">Who carries the money for it, if anyone does.</param>
/// <param name="Version">Send this number along when changing the order.</param>
/// <param name="PlacedAt">When it was placed.</param>
public sealed record OrderInfo(OrderDraft Content, FulfilmentStatus Status, Guid? CashHolderId, int Version, DateTimeOffset PlacedAt)
{
    /// <summary>The invoice that waits for its money. Until then, the order cannot be changed.</summary>
    public OrderInvoice? Invoice { get; init; }
}
