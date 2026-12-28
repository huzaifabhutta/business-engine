namespace Engine.Contracts.Reports;

/// <summary>The stock of one item, variant, tag and location in a period.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The variant, if the item has them.</param>
/// <param name="StockTag">The group within the stock, if there is one.</param>
/// <param name="Location">Where it is.</param>
/// <param name="ItemName">The item's present name.</param>
/// <param name="Unit">What is counted.</param>
/// <param name="Before">The quantity before the first day.</param>
/// <param name="In">What came in.</param>
/// <param name="Out">What went out, as a positive number.</param>
public sealed record StockRecord(
    Guid SiteId, Guid ItemId, Guid? VariantId, string? StockTag, string Location, string ItemName, string Unit, decimal Before, decimal In, decimal Out);
