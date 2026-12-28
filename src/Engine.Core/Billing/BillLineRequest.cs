using Engine.Core.Amounts;

namespace Engine.Core.Billing;

/// <summary>One line to calculate.</summary>
/// <param name="Name">Used in messages.</param>
/// <param name="Quantity">More than zero.</param>
/// <param name="UnitPrice">Price for one.</param>
/// <param name="PriceBasis">Whether the price includes tax.</param>
/// <param name="Discount">Discount on this line only.</param>
/// <param name="TaxCategory">Decides the rate.</param>
public sealed record BillLineRequest(
    string Name, Quantity Quantity, Money UnitPrice, PriceBasis PriceBasis, Money Discount, string TaxCategory);
