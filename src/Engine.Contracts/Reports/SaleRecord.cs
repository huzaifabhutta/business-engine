using Engine.Contracts.Sales;

namespace Engine.Contracts.Reports;

/// <summary>Credit notes have negative quantities and amounts, so adding records up gives the net figures.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="OrderId">The order it came from, if any.</param>
/// <param name="SiteId">The site.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="InvoiceNumber">The document's number.</param>
/// <param name="Lines">What was sold or returned.</param>
/// <param name="Net">Before tax.</param>
/// <param name="Tax">The tax.</param>
/// <param name="Total">Net and tax together.</param>
public sealed record SaleRecord(
    Guid DocumentId, DocumentKind Kind, Guid? OrderId, Guid SiteId, DateOnly BusinessDate, string InvoiceNumber,
    IReadOnlyList<SaleRecordLine> Lines, decimal Net, decimal Tax, decimal Total);
