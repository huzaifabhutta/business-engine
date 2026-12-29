using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>A payment, and what became of it.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Position">Which payment of it.</param>
/// <param name="SiteId">The site.</param>
/// <param name="InvoiceNumber">The number of the sale.</param>
/// <param name="Date">The business date.</param>
/// <param name="Amount">What the customer paid.</param>
/// <param name="Reference">The number that was written down with it.</param>
/// <param name="Status">Matched, waiting or missing.</param>
public sealed record PaymentInfo(
    Guid DocumentId, int Position, Guid SiteId, string InvoiceNumber, DateOnly Date, decimal Amount, string? Reference, SettlementStatus Status);
