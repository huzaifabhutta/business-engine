using Engine.Contracts.Receipts;

namespace Engine.Contracts.Cash;

/// <summary>Cash that somebody took away from the counter.</summary>
/// <param name="SaleId">The sale.</param>
/// <param name="InvoiceNumber">Its number.</param>
/// <param name="Amount">In rupees.</param>
/// <param name="PaidAt">When.</param>
/// <param name="Notes">What modules know about it, such as where the customer sat.</param>
public sealed record CollectedPayment(Guid SaleId, string InvoiceNumber, decimal Amount, DateTimeOffset PaidAt, IReadOnlyList<ReceiptNote> Notes);
