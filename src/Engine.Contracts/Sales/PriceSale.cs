using Engine.Contracts.Queries;

namespace Engine.Contracts.Sales;

/// <summary>What a sale would cost, for each way of paying. The same calculation completes the sale later.</summary>
/// <param name="Lines">What would be sold.</param>
/// <param name="BillDiscount">Discount on the whole bill, in rupees.</param>
public sealed record PriceSale(IReadOnlyList<SaleLine> Lines, decimal BillDiscount) : IQuery<SalePrice>;
