namespace Engine.Contracts.Cash;

/// <summary>What somebody holds since they last gave cash to a counter.</summary>
/// <param name="Amount">Everything together. It can be more than the payments, if a part was missing at the last time.</param>
/// <param name="OfferedAt">When they told the counter that they bring it, or null.</param>
/// <param name="Payments">What came in since then, the newest first.</param>
public sealed record OwnCash(decimal Amount, DateTimeOffset? OfferedAt, IReadOnlyList<CollectedPayment> Payments);
