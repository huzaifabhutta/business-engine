using Engine.Contracts.Sales;
using Engine.Core.Amounts;

namespace Engine.Runtime.Documents;

/// <summary>One payment of a finished document. On a credit note, the money that was given back.</summary>
/// <param name="Method">How it was paid.</param>
/// <param name="Amount">Always more than zero.</param>
/// <param name="Reference">The bank's or wallet's number.</param>
public sealed record FinishedPayment(PaymentMethod Method, Money Amount, string? Reference);
