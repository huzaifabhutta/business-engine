using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>A decision, and who made it.</summary>
/// <param name="Decision">What was decided.</param>
/// <param name="Reason">Why, if someone wrote it down.</param>
/// <param name="Person">The name of the person.</param>
/// <param name="At">When.</param>
public sealed record RecordedDecision(MatchDecision Decision, string? Reason, string Person, DateTimeOffset At);
