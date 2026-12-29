namespace Engine.Runtime.Settlements;

/// <summary>One method in one period.</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
/// <param name="Today">The date on the wall, for new entries.</param>
/// <param name="Terms">Its terms, the newest first.</param>
/// <param name="Payments">How many payments are in each state, and how much that is.</param>
/// <param name="Money">The same for the money received.</param>
/// <param name="Fees">What was kept of the matched payments.</param>
/// <param name="Expected">The payments, the oldest first.</param>
/// <param name="Received">The money received, the oldest first. The money of each matched payment is here too, also when it came after the last day.</param>
public sealed record SettlementInfo(
    DateOnly From, DateOnly To, DateOnly Today, IReadOnlyList<TermsInfo> Terms, IReadOnlyList<SettlementTotal> Payments, IReadOnlyList<SettlementTotal> Money, decimal Fees,
    IReadOnlyList<PaymentInfo> Expected, IReadOnlyList<MoneyInfo> Received);
