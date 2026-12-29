namespace Engine.Core.Settlements;

/// <summary>The payments of one method, compared with the money received.</summary>
/// <param name="Payments">Each payment, in the order given.</param>
/// <param name="Received">All money received, in the order given.</param>
public sealed record SettlementResult(IReadOnlyList<PaymentOutcome> Payments, IReadOnlyList<MoneyOutcome> Received);
