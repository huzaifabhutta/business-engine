using Engine.Contracts.Queries;

namespace Engine.Contracts.Sales;

/// <summary>What a sale would cost, for each way of paying. The same calculation completes the sale later.</summary>
/// <param name="Lines">What would be sold.</param>
/// <param name="BillDiscount">Discount on the whole bill, in rupees.</param>
public sealed record PriceSale(IReadOnlyList<SaleLine> Lines, decimal BillDiscount) : IQuery<SalePrice>
{
    /// <summary>The order, or the sale if there is no order. A discount that was approved for it needs no second approval.</summary>
    public Guid? SubjectId { get; init; }
}
