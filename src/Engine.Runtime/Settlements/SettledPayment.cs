using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>A payment whose money has to arrive, and where to find its sale.</summary>
/// <param name="Payment">The payment.</param>
/// <param name="SiteId">The site.</param>
/// <param name="InvoiceNumber">The number of the sale or credit note.</param>
public sealed record SettledPayment(ExpectedPayment Payment, Guid SiteId, string InvoiceNumber);
