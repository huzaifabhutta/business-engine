namespace Engine.Runtime.Settlements;

/// <summary>One method in one period.</summary>
/// <param name="Terms">Its terms, the newest first.</param>
/// <param name="Payments">How many payments are in each state, and how much that is.</param>
/// <param name="Money">The same for the money received.</param>
/// <param name="Fees">What was kept of the matched payments.</param>
/// <param name="Expected">The payments, the oldest first.</param>
/// <param name="Received">The money received, the oldest first.</param>
public sealed record SettlementInfo(
    IReadOnlyList<TermsInfo> Terms, IReadOnlyList<SettlementTotal> Payments, IReadOnlyList<SettlementTotal> Money, decimal Fees,
    IReadOnlyList<PaymentInfo> Expected, IReadOnlyList<MoneyInfo> Received);
