namespace Engine.Contracts.Receipts;

/// <summary>One line of a receipt.</summary>
/// <param name="Name">The item's name at the time of sale.</param>
/// <param name="Quantity">How many.</param>
/// <param name="UnitPrice">Price for one.</param>
/// <param name="Discount">Includes the line's share of a whole-bill discount.</param>
/// <param name="TaxRatePercent">The tax rate used.</param>
/// <param name="Tax">The tax on this line.</param>
/// <param name="Total">What the customer pays for this line.</param>
public sealed record ReceiptLine(
    string Name, decimal Quantity, decimal UnitPrice, decimal Discount, decimal TaxRatePercent, decimal Tax, decimal Total)
{
    /// <summary>The item's name in the second language of the business at the time of sale, or null.</summary>
    public string? SecondName { get; init; }
}
