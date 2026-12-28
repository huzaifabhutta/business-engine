namespace Engine.Contracts.Sales;

/// <summary>What a customer would pay.</summary>
/// <param name="Discount">All discounts together.</param>
/// <param name="Net">Before tax.</param>
/// <param name="Tax">All tax together.</param>
/// <param name="Total">Net and tax together.</param>
public sealed record SaleTotal(decimal Discount, decimal Net, decimal Tax, decimal Total);
