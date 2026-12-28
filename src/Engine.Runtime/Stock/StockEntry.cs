using Engine.Core.Amounts;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Stock;

/// <summary>Stock that came in or went out.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The sellable version of it.</param>
/// <param name="StockTag">Separates stock of the same item.</param>
/// <param name="Location">Where at the site it is.</param>
/// <param name="Change">Above zero when it came in, below zero when it went out.</param>
/// <param name="Kind">Why it moved.</param>
/// <param name="Reason">An explanation, if one was given.</param>
/// <param name="DocumentId">The sale or credit note it belongs to.</param>
/// <param name="Stamp">Who and when.</param>
public sealed record StockEntry(
    Guid ItemId, Guid? VariantId, string? StockTag, string Location, Quantity Change, StockEntryKind Kind, string? Reason, Guid? DocumentId,
    EntryStamp Stamp)
{
    /// <summary>The place that is used when nobody names one.</summary>
    public const string MainLocation = "main";
}
