using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;

namespace Engine.Runtime.Documents;

/// <summary>One line of a finished document, with the names, prices and rates of that day.</summary>
/// <param name="LineId">The line's ID.</param>
/// <param name="OriginalLineId">On a credit note, the line of the sale that is returned.</param>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The version of the item, if any.</param>
/// <param name="StockTag">The stock tag, if any.</param>
/// <param name="Name">The name that was shown.</param>
/// <param name="Quantity">Always more than zero, also on a credit note.</param>
/// <param name="UnitPrice">Price for one.</param>
/// <param name="PriceBasis">Whether that price includes tax.</param>
/// <param name="Discount">All discount on this line.</param>
/// <param name="Net">After discount and without tax.</param>
/// <param name="Tax">The tax.</param>
/// <param name="TaxCategory">The tax category.</param>
/// <param name="TaxRate">The rate that was used.</param>
public sealed record FinishedLine(
    Guid LineId, Guid? OriginalLineId, Guid ItemId, Guid? VariantId, string? StockTag, string Name, Quantity Quantity,
    Money UnitPrice, PriceBasis PriceBasis, Money Discount, Money Net, Money Tax, string TaxCategory, TaxRate TaxRate)
{
    /// <summary>What modules added to the line.</summary>
    public IReadOnlyDictionary<string, string>? Attributes { get; init; }

    /// <summary>What was paid for this line.</summary>
    public Money Total => Net + Tax;
}
