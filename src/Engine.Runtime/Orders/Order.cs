using System.Text.Json;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Json;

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
    /// <summary>The order that this one was joined with, and which has its lines now.</summary>
    public Guid? JoinedInto { get; init; }

    /// <summary>Who asked for it, or for a part of it, over the internet. They may add to it without waiting for the staff.</summary>
    public IReadOnlyList<OrderSender> Senders { get; init; } = [];

    /// <summary>The invoice that waits for its money. The order must stay as it says.</summary>
    public OrderInvoice? Invoice { get; init; }

    /// <summary>Whether there was ever an invoice for it. The lines of the next one then need new IDs.</summary>
    public bool WasInvoiced { get; init; }

    /// <summary>Whether its content can still change.</summary>
    public bool IsOpen => SaleId is null && Status is (FulfilmentStatus.Requested or FulfilmentStatus.Accepted or FulfilmentStatus.Ready);

    /// <summary>What screens and modules see of it.</summary>
    /// <returns>The order, without what only the engine needs.</returns>
    public OrderInfo Describe() => new(Content, Status, CashHolderId, Version, PlacedAt) { Invoice = Invoice };

    /// <summary>Whether a sale has exactly these lines. Only discounts may differ, because they can be given when paying.</summary>
    /// <param name="lines">The lines of the sale.</param>
    /// <returns>True when nothing was added, left out or changed.</returns>
    public bool HasLines(IEnumerable<SaleLine> lines) => Comparable(Content.Lines).SequenceEqual(Comparable(lines), StringComparer.Ordinal);

    private static IEnumerable<string> Comparable(IEnumerable<SaleLine> lines) => lines.OrderBy(l => l.LineId).Select(l => JsonSerializer.Serialize(
        l with
        {
            Discount = 0,
            Quantity = Exact(l.Quantity),
            UnitPrice = Exact(l.UnitPrice),
            Attributes = l.Attributes is { Count: > 0 } ? new SortedDictionary<string, string>(l.Attributes.ToDictionary(), StringComparer.Ordinal) : null,
        },
        EngineJson.Options));

    /// <summary>1 and 1.00 are the same amount, but not the same text.</summary>
    private static decimal Exact(decimal value) => value / 1.0000000000000000000000000000m;
}
