using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Orders;

/// <summary>What a customer wants, until it becomes a sale.</summary>
/// <param name="Content">The channel, lines, fulfilment, advance payments and attributes.</param>
/// <param name="Status">How far the goods are.</param>
/// <param name="CashHolderId">Who has the goods and takes the cash, if that is not the drawer.</param>
/// <param name="SaleId">The sale it became.</param>
/// <param name="Version">Goes up with every change.</param>
/// <param name="PlacedAt">When it was placed.</param>
public sealed record Order(
    OrderDraft Content, FulfilmentStatus Status, Guid? CashHolderId, Guid? SaleId, int Version, DateTimeOffset PlacedAt)
{
    /// <summary>Whether its content can still change.</summary>
    public bool IsOpen => SaleId is null && Status is (FulfilmentStatus.Requested or FulfilmentStatus.Accepted or FulfilmentStatus.Ready);

    /// <summary>Whether a sale has exactly these lines. Only discounts may differ, because they can be given when paying.</summary>
    /// <param name="lines">The lines of the sale.</param>
    /// <returns>True when nothing was added, left out or changed.</returns>
    public bool HasLines(IEnumerable<SaleLine> lines) => Comparable(Content.Lines).SequenceEqual(Comparable(lines));

    private static IEnumerable<SaleLine> Comparable(IEnumerable<SaleLine> lines) => lines.Select(l => l with { Discount = 0 }).OrderBy(l => l.LineId);
}
