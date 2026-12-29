using Engine.Core.Amounts;

namespace Engine.Core.Settlements;

/// <summary>A payment whose money has to arrive from a bank, wallet or card company.</summary>
/// <param name="Key">Which payment.</param>
/// <param name="Amount">What the customer paid. Below zero when it was paid back.</param>
/// <param name="Date">The business date.</param>
/// <param name="Reference">The number that was written down with it, if any.</param>
public sealed record ExpectedPayment(PaymentKey Key, Money Amount, DateOnly Date, string? Reference);
