using Engine.Contracts.Receipts;

namespace Engine.Contracts.Sales;

/// <summary>A finished sale or credit note, as screens see it. All amounts are above zero, also on a credit note.</summary>
/// <param name="DocumentId">Its ID.</param>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="InvoiceNumber">Its number.</param>
/// <param name="CompletedAt">When it was made.</param>
/// <param name="OperatorId">Who made it.</param>
/// <param name="OriginalDocumentId">The sale that a credit note corrects.</param>
/// <param name="Lines">What was sold or returned.</param>
/// <param name="Payments">How it was paid, or paid back.</param>
/// <param name="Total">Net and tax together.</param>
public sealed record SaleInfo(
    Guid DocumentId, DocumentKind Kind, string InvoiceNumber, DateTimeOffset CompletedAt, Guid OperatorId, Guid? OriginalDocumentId,
    IReadOnlyList<SaleInfoLine> Lines, IReadOnlyList<Payment> Payments, decimal Total)
{
    /// <summary>How far it is, if it was an invoice before the money was there. The payments are then only those that were received.</summary>
    public InvoiceState? State { get; init; }

    /// <summary>What modules know about it, such as where the customer sat. A credit note has those of its sale.</summary>
    public IReadOnlyList<ReceiptNote> Notes { get; init; } = [];
}
