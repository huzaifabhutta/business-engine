namespace Engine.Contracts.Tax;

/// <summary>One line for the tax authority. Amount minus discount plus tax is exactly what was paid.</summary>
/// <param name="Code">The code of the item.</param>
/// <param name="Name">The name on the receipt.</param>
/// <param name="Classification">The authority's code for this kind of goods or service, or null if none was entered.</param>
/// <param name="Quantity">How many.</param>
/// <param name="TaxRatePercent">The rate that was used.</param>
/// <param name="Amount">Without tax, before the discount.</param>
/// <param name="Discount">All discount, without tax.</param>
/// <param name="Tax">The tax.</param>
/// <param name="Total">What was paid.</param>
public sealed record TaxDocumentLine(
    string Code, string Name, string? Classification, decimal Quantity, decimal TaxRatePercent, decimal Amount, decimal Discount, decimal Tax, decimal Total);
