using Engine.Contracts.Sales;

namespace Engine.Contracts.Tax;

/// <summary>A finished sale or credit note as a tax authority needs it. All amounts are more than zero, also on a credit note.</summary>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="InvoiceNumber">The number of the business.</param>
/// <param name="OriginalInvoiceNumber">On a credit note, the number of the sale.</param>
/// <param name="CompletedAt">When it was made, in the time of the site.</param>
/// <param name="Registration">The authority's number of the station.</param>
/// <param name="IsTestMode">Whether it is only for testing.</param>
/// <param name="Lines">What was sold or returned.</param>
/// <param name="Payments">How it was paid, or paid back.</param>
public sealed record TaxDocument(
    DocumentKind Kind, string InvoiceNumber, string? OriginalInvoiceNumber, DateTimeOffset CompletedAt, string Registration, bool IsTestMode,
    IReadOnlyList<TaxDocumentLine> Lines, IReadOnlyList<Payment> Payments);
