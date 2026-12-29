using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>What a person decided.</summary>
/// <param name="Action">What.</param>
/// <param name="Person">Who.</param>
/// <param name="At">When.</param>
/// <param name="Reason">Why, if it was written down.</param>
public sealed record DecisionInfo(MatchAction Action, string Person, DateTimeOffset At, string? Reason);
