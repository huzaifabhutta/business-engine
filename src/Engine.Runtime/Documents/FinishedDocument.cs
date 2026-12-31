using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Taxes;

namespace Engine.Runtime.Documents;

/// <summary>
/// A completed sale or credit note. It holds everything a receipt or report will ever need, so later changes to
/// items, prices or rates cannot reach it. It cannot exist unless its payments add up. The money itself can come later.
/// </summary>
public sealed record FinishedDocument
{
    /// <summary>Creates a finished document, or refuses it if the payments do not match.</summary>
    /// <param name="lines">What was sold or returned.</param>
    /// <param name="payments">How it was paid, or paid back.</param>
    public FinishedDocument(IReadOnlyList<FinishedLine> lines, IReadOnlyList<FinishedPayment> payments)
    {
        if (lines.Count == 0) throw new RefusedException("document.empty", "There are no items.");
        if (payments.Any(p => p.Amount <= Money.Zero))
            throw new RefusedException("document.payment-invalid", "A payment must be more than zero.");

        Lines = lines;
        Payments = payments;
        Discount = Money.Sum(lines.Select(l => l.Discount));
        Net = Money.Sum(lines.Select(l => l.Net));
        Tax = Money.Sum(lines.Select(l => l.Tax));

        var paid = Money.Sum(payments.Select(p => p.Amount));
        if (paid != Total) throw new RefusedException("document.not-paid", $"The total is {Total}, but the payments are {paid}.");
    }

    /// <summary>The document's ID.</summary>
    public required Guid DocumentId { get; init; }

    /// <summary>Sale or credit note.</summary>
    public required DocumentKind Kind { get; init; }

    /// <summary>On a credit note, the sale it corrects.</summary>
    public Guid? OriginalDocumentId { get; init; }

    /// <summary>The order it completed, if any.</summary>
    public Guid? OrderId { get; init; }

    /// <summary>Who bought it, if known.</summary>
    public Guid? ContactId { get; init; }

    /// <summary>The site.</summary>
    public required Guid SiteId { get; init; }

    /// <summary>Who made it.</summary>
    public required Guid OperatorId { get; init; }

    /// <summary>The number people and tax authorities use.</summary>
    public required string InvoiceNumber { get; init; }

    /// <summary>When it was made.</summary>
    public required DateTimeOffset CompletedAt { get; init; }

    /// <summary>The business day it counts towards.</summary>
    public required DateOnly BusinessDate { get; init; }

    /// <summary>Who sold, as shown on the receipt.</summary>
    public required ReceiptHeader Header { get; init; }

    /// <summary>True if it is not a real invoice.</summary>
    public required bool IsTestMode { get; init; }

    /// <summary>How the tax authority treated discounts that day.</summary>
    public required DiscountBasis DiscountBasis { get; init; }

    /// <summary>The language of the receipt.</summary>
    public required string Language { get; init; }

    /// <summary>The words on the receipt, by engine name.</summary>
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>What was sold or returned.</summary>
    public IReadOnlyList<FinishedLine> Lines { get; }

    /// <summary>How it was paid, or paid back.</summary>
    public IReadOnlyList<FinishedPayment> Payments { get; }

    /// <summary>All discounts together.</summary>
    public Money Discount { get; }

    /// <summary>Before tax.</summary>
    public Money Net { get; }

    /// <summary>All tax together.</summary>
    public Money Tax { get; }

    /// <summary>Net and tax together.</summary>
    public Money Total => Net + Tax;

    /// <summary>What a command answers about it.</summary>
    /// <returns>Its number and its totals.</returns>
    public CompletedSale ToResult() => new(DocumentId, InvoiceNumber, Net.Amount, Tax.Amount, Total.Amount);

    /// <summary>The document as reports see it. Credit notes become negative, so that adding up gives the net figures.</summary>
    /// <returns>The record.</returns>
    public SaleRecord ToSaleRecord()
    {
        var sign = Kind == DocumentKind.CreditNote ? -1 : 1;
        return new SaleRecord(
            DocumentId, Kind, OrderId, SiteId, OperatorId, BusinessDate, CompletedAt, InvoiceNumber,
            [.. Lines.Select(l => new SaleRecordLine(
                l.LineId, l.ItemId, l.VariantId, l.StockTag, l.Name, sign * l.Quantity.Value,
                sign * l.Discount.Amount, sign * l.Net.Amount, sign * l.Tax.Amount, l.TaxRate.Percent))],
            [.. Payments.Select(p => new Payment(p.Method, sign * p.Amount.Amount, p.Reference))],
            sign * Net.Amount, sign * Tax.Amount, sign * Total.Amount);
    }
}
