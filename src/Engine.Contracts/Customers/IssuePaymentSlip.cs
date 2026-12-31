using Engine.Contracts.Commands;
using Engine.Contracts.Receipts;

namespace Engine.Contracts.Customers;

/// <summary>Records one more copy of the slip for a payment, and returns its content. Only the first copy is the original.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="Medium">Paper or digital.</param>
public sealed record IssuePaymentSlip(Guid PaymentId, ReceiptMedium Medium) : ICommand<PaymentSlip>;
