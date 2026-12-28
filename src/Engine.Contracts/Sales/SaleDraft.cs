namespace Engine.Contracts.Sales;

/// <summary>A sale that is about to be completed.</summary>
/// <param name="SaleId">The new sale's ID.</param>
/// <param name="OrderId">The order it completes, if there was one.</param>
/// <param name="Lines">What is sold.</param>
/// <param name="BillDiscount">Discount on the whole bill, in rupees.</param>
/// <param name="Payments">Must add up to the total.</param>
public sealed record SaleDraft(
    Guid SaleId, Guid? OrderId, IReadOnlyList<SaleLine> Lines, decimal BillDiscount, IReadOnlyList<Payment> Payments)
{
    /// <summary>The customer, if known. Needed to sell on credit.</summary>
    public Guid? ContactId { get; init; }
}
