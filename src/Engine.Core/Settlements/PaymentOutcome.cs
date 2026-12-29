namespace Engine.Core.Settlements;

/// <summary>What became of a payment.</summary>
/// <param name="Payment">The payment.</param>
/// <param name="Status">Matched, waiting or missing.</param>
/// <param name="SettlementId">The money that belongs to it.</param>
/// <param name="Reason">Why they belong together.</param>
public sealed record PaymentOutcome(ExpectedPayment Payment, SettlementStatus Status, Guid? SettlementId, MatchReason? Reason);
