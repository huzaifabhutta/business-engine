using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace Engine.Contracts.Receipts;

/// <summary>What a receipt says. Content only: no paper size, fonts or printer commands.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Kind">Sale or credit note.</param>
/// <param name="InvoiceNumber">The document's number.</param>
/// <param name="CompletedAt">When the sale or return was made.</param>
/// <param name="Header">Who sold.</param>
/// <param name="Lines">What was sold.</param>
/// <param name="Discount">All discounts together.</param>
/// <param name="Net">Before tax.</param>
/// <param name="Tax">All tax together.</param>
/// <param name="Total">What the customer pays.</param>
/// <param name="Payments">How it was paid.</param>
/// <param name="TaxResult">Where it stands with the tax authority.</param>
/// <param name="Notes">Extra information from modules.</param>
/// <param name="CopyNumber">1 for the original.</param>
/// <param name="IssuedAt">When this copy was made.</param>
/// <param name="IssuedBy">Who made this copy.</param>
/// <param name="IsTestMode">True if it is not a real tax invoice, because the site is in test mode.</param>
/// <param name="Language">The language of the labels.</param>
/// <param name="Labels">The words to print, by engine name, as they were at the time of sale.</param>
public sealed record Receipt(
    Guid DocumentId, DocumentKind Kind, string InvoiceNumber, DateTimeOffset CompletedAt, ReceiptHeader Header,
    IReadOnlyList<ReceiptLine> Lines, decimal Discount, decimal Net, decimal Tax, decimal Total,
    IReadOnlyList<Payment> Payments, TaxResult TaxResult, IReadOnlyList<ReceiptNote> Notes,
    int CopyNumber, DateTimeOffset IssuedAt, string IssuedBy, bool IsTestMode,
    string Language, IReadOnlyDictionary<string, string> Labels)
{
    /// <summary>What is still to be paid, or null if everything was paid. The payments then only say how.</summary>
    public decimal? Due { get; init; }

    /// <summary>Who owes it, when it was sold on credit. Otherwise null.</summary>
    public string? CustomerName { get; init; }

    /// <summary>The counter where it is printed, if it was asked for on a device away from a counter. Otherwise null.</summary>
    public Guid? CounterId { get; init; }

    /// <summary>True for every copy after the first. The copy must then be marked "Duplicate".</summary>
    public bool IsDuplicate => CopyNumber > 1;
}
