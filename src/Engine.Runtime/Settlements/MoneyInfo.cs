using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>Money received, and where it belongs.</summary>
/// <param name="SettlementId">The money.</param>
/// <param name="Date">The day it arrived.</param>
/// <param name="Amount">What arrived.</param>
/// <param name="Reference">The number in the statement.</param>
/// <param name="Status">Matched, unknown or set aside.</param>
/// <param name="MatchedBy">Why it belongs to the payment.</param>
/// <param name="Payment">The payment that it belongs to.</param>
/// <param name="Candidates">The payments to choose from when it is unknown.</param>
/// <param name="LastDecision">What a person decided about it last.</param>
public sealed record MoneyInfo(
    Guid SettlementId, DateOnly Date, decimal Amount, string? Reference, SettlementStatus Status, MatchReason? MatchedBy, PaymentInfo? Payment,
    IReadOnlyList<PaymentInfo> Candidates, DecisionInfo? LastDecision);
