using Engine.Contracts.Commands;

namespace Engine.Contracts.Stock;

/// <summary>Records stock that arrives, is lost or was counted. Returns how much of the item there is now.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The sellable version of it.</param>
/// <param name="StockTag">Separates stock of the same item.</param>
/// <param name="Change">Above zero when it comes in.</param>
/// <param name="Reason">Why.</param>
/// <param name="Location">Where at the site it is, if there is more than one place.</param>
public sealed record ChangeStock(
    Guid ItemId, Guid? VariantId, string? StockTag, decimal Change, string Reason, string? Location = null) : ICommand<decimal>;
