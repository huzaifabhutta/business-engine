namespace Engine.Contracts.Items;

/// <summary>An item as screens see it.</summary>
/// <param name="ItemId">Its ID.</param>
/// <param name="Code">What is typed or scanned.</param>
/// <param name="Name">Its name.</param>
/// <param name="Unit">What is counted.</param>
/// <param name="TaxCategory">Which tax rate it has.</param>
/// <param name="Price">The price of one unit.</param>
/// <param name="IncludesTax">Whether the price already contains the tax.</param>
/// <param name="IsStockTracked">Whether stock is counted.</param>
/// <param name="Attributes">What modules added.</param>
public sealed record ItemInfo(
    Guid ItemId, string Code, string Name, string Unit, string TaxCategory, decimal Price, bool IncludesTax, bool IsStockTracked,
    IReadOnlyDictionary<string, string> Attributes);
