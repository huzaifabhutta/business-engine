using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace Engine.Contracts.Reports;

/// <summary>Credit notes have negative quantities and amounts, so adding records up gives the net figures.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="OrderId">The order it came from, if any.</param>
/// <param name="SiteId">The site.</param>
/// <param name="OperatorId">Who made it.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="CompletedAt">When it was made, in the time of the site.</param>
/// <param name="InvoiceNumber">The document's number.</param>
/// <param name="Lines">What was sold or returned.</param>
/// <param name="Payments">How it was to be paid, or paid back. What was received is in <see cref="PaymentRecord"/>.</param>
/// <param name="Net">Before tax.</param>
/// <param name="Tax">The tax.</param>
/// <param name="Total">Net and tax together.</param>
public sealed record SaleRecord(
    Guid DocumentId, DocumentKind Kind, Guid? OrderId, Guid SiteId, Guid OperatorId, DateOnly BusinessDate, DateTimeOffset CompletedAt,
    string InvoiceNumber,
    IReadOnlyList<SaleRecordLine> Lines, IReadOnlyList<Payment> Payments, decimal Net, decimal Tax, decimal Total)
{
    /// <summary>What the tax authority said. This can still change after the day is closed.</summary>
    public TaxStatus TaxStatus { get; init; }

    /// <summary>True for an invoice that was cancelled before anyone paid it. Its credit note takes the amounts back.</summary>
    public bool IsCancelled { get; init; }

    /// <summary>How many visits of a customer it stands for. A credit note is none, and neither is a cancelled invoice.</summary>
    public int Visits => Kind == DocumentKind.Sale && !IsCancelled ? 1 : 0;
}
