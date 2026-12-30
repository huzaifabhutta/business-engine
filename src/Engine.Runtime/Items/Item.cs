using Engine.Contracts.Items;
using Engine.Core.Amounts;
using Engine.Core.Billing;

namespace Engine.Runtime.Items;

/// <summary>Anything that is sold.</summary>
/// <param name="ItemId">Its ID.</param>
/// <param name="Code">Short code that is unique in the business.</param>
/// <param name="Name">The name on the bill.</param>
/// <param name="Unit">What the quantity counts, for example "piece".</param>
/// <param name="TaxCategory">Which tax rule applies.</param>
/// <param name="Price">The price of one unit.</param>
/// <param name="PriceBasis">Whether the price includes tax.</param>
/// <param name="IsStockTracked">False for a service.</param>
/// <param name="IsActive">False when it is no longer sold.</param>
/// <param name="Attributes">Named values that only the modules understand. All of them are kept, also unknown ones.</param>
public sealed record Item(
    Guid ItemId, string Code, string Name, string Unit, string TaxCategory, Money Price, PriceBasis PriceBasis,
    bool IsStockTracked, bool IsActive, IReadOnlyDictionary<string, string> Attributes)
{
    /// <summary>Its name in the second language of the business, or null.</summary>
    internal string? SecondName => Attributes.GetValueOrDefault(ItemAttributes.SecondName);
}
