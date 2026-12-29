namespace Engine.Core.Settlements;

/// <summary>Where money received belongs.</summary>
/// <param name="Money">The money.</param>
/// <param name="Status">Matched, unknown or set aside.</param>
/// <param name="Payment">The payment that it belongs to.</param>
/// <param name="Reason">Why they belong together.</param>
/// <param name="Candidates">The payments that a person can choose from when it is unknown.</param>
public sealed record MoneyOutcome(
    ReceivedMoney Money, SettlementStatus Status, PaymentKey? Payment, MatchReason? Reason, IReadOnlyList<PaymentKey> Candidates);
