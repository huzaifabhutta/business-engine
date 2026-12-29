namespace Engine.Core.Settlements;

/// <summary>A decision of a person. Decisions are kept in the order in which they were made.</summary>
/// <param name="Action">What was decided.</param>
/// <param name="SettlementId">The money received.</param>
/// <param name="Payment">The payment, when it is about one.</param>
public sealed record MatchDecision(MatchAction Action, Guid SettlementId, PaymentKey? Payment);
