namespace Engine.Contracts.Sales;

/// <summary>One line of an order or sale.</summary>
/// <param name="LineId">The line's own ID.</param>
/// <param name="ItemId">The item sold.</param>
/// <param name="VariantId">The version of the item, if it has versions.</param>
/// <param name="StockTag">Separates stock of the same item, if the business does that.</param>
/// <param name="Name">The name at the time of sale.</param>
/// <param name="Quantity">Up to 3 decimal places.</param>
/// <param name="UnitPrice">Price for one, in rupees.</param>
/// <param name="Discount">Discount on this line, in rupees.</param>
/// <param name="TaxCategory">Decides the tax rate.</param>
public sealed record SaleLine(
    Guid LineId, Guid ItemId, Guid? VariantId, string? StockTag, string Name,
    decimal Quantity, decimal UnitPrice, decimal Discount, string TaxCategory)
{
    /// <summary>What modules add to the line, such as a note or a choice. The engine keeps it and gives it no meaning.</summary>
    public IReadOnlyDictionary<string, string>? Attributes { get; init; }
}
