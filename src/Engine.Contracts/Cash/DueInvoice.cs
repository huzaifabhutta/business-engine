using Engine.Contracts.Receipts;

namespace Engine.Contracts.Cash;

/// <summary>An invoice that nobody has paid yet.</summary>
/// <param name="SaleId">Its ID.</param>
/// <param name="OrderId">Its order.</param>
/// <param name="InvoiceNumber">Its number.</param>
/// <param name="Amount">What is still to be paid.</param>
/// <param name="IssuedAt">When it was made.</param>
/// <param name="OperatorId">Who made it.</param>
/// <param name="Notes">What modules know about it, such as where the customer sat.</param>
public sealed record DueInvoice(
    Guid SaleId, Guid? OrderId, string InvoiceNumber, decimal Amount, DateTimeOffset IssuedAt, Guid OperatorId, IReadOnlyList<ReceiptNote> Notes);
