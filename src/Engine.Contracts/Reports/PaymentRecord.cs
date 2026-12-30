using Engine.Contracts.Sales;

namespace Engine.Contracts.Reports;

/// <summary>The money of one day, one way of paying and one direction. It counts when it was received, not when its invoice was made.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="BusinessDate">The day of the money.</param>
/// <param name="Kind">Received for sales, or given back for credit notes.</param>
/// <param name="Method">How it was paid.</param>
/// <param name="Amount">Below zero if it was given back.</param>
public sealed record PaymentRecord(Guid SiteId, DateOnly BusinessDate, DocumentKind Kind, PaymentMethod Method, decimal Amount);
