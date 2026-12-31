using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Customers;

/// <summary>What the slip for a payment says. It is no invoice, because nothing was sold.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="Header">The business, and who took the money.</param>
/// <param name="CustomerName">Who paid.</param>
/// <param name="PaidAt">When.</param>
/// <param name="Method">How.</param>
/// <param name="Reference">What the payment can be found by.</param>
/// <param name="Amount">How much.</param>
/// <param name="Balance">What they still owed afterwards.</param>
/// <param name="CopyNumber">1 for the original.</param>
/// <param name="IssuedAt">When this copy was given out.</param>
/// <param name="IssuedBy">Who gave it out.</param>
/// <param name="IsTestMode">Whether the site only tests.</param>
/// <param name="Language">The language of the words.</param>
/// <param name="Labels">The words.</param>
public sealed record PaymentSlip(
    Guid PaymentId, ReceiptHeader Header, string CustomerName, DateTimeOffset PaidAt, PaymentMethod Method, string? Reference, decimal Amount, decimal Balance,
    int CopyNumber, DateTimeOffset IssuedAt, string IssuedBy, bool IsTestMode, string Language, IReadOnlyDictionary<string, string> Labels)
{
    /// <summary>Whether it has to say that it is a copy.</summary>
    public bool IsDuplicate => CopyNumber > 1;
}
