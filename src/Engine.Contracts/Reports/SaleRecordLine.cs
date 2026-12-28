namespace Engine.Contracts.Reports;

/// <summary>One line of a finished sale or credit note, for reports.</summary>
/// <param name="LineId">The line's ID.</param>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The version of the item, if any.</param>
/// <param name="StockTag">The stock tag, if any.</param>
/// <param name="Name">The name at the time of sale.</param>
/// <param name="Quantity">Negative on a credit note.</param>
/// <param name="Discount">Negative on a credit note.</param>
/// <param name="Net">Before tax. Negative on a credit note.</param>
/// <param name="Tax">Negative on a credit note.</param>
/// <param name="TaxRatePercent">The rate that was used.</param>
public sealed record SaleRecordLine(
    Guid LineId, Guid ItemId, Guid? VariantId, string? StockTag, string Name, decimal Quantity,
    decimal Discount, decimal Net, decimal Tax, decimal TaxRatePercent);
