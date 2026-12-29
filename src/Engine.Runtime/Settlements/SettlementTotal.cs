using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>All of one state.</summary>
/// <param name="Status">The state.</param>
/// <param name="Count">How many.</param>
/// <param name="Amount">How much together.</param>
public sealed record SettlementTotal(SettlementStatus Status, int Count, decimal Amount);
