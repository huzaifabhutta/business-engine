using Engine.Contracts.Sales;

namespace Engine.Contracts.Tax;

/// <summary>An invoice without a tax number.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="InvoiceNumber">The number of the business.</param>
/// <param name="OriginalInvoiceNumber">On a credit note, the number of the sale.</param>
/// <param name="CompletedAt">When it was made.</param>
/// <param name="Total">What was paid, or paid back.</param>
/// <param name="Status">Pending, rejected or uncertain.</param>
/// <param name="Reason">One of <see cref="TaxReasons"/>, or what the authority said, or null.</param>
public sealed record TaxBacklogInvoice(
    Guid DocumentId, DocumentKind Kind, string InvoiceNumber, string? OriginalInvoiceNumber, DateTimeOffset CompletedAt, decimal Total, TaxStatus Status, string? Reason);
