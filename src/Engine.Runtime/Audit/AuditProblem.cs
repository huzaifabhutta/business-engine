namespace Engine.Runtime.Audit;

/// <summary>The first place where the audit chain is broken.</summary>
/// <param name="Sequence">The number of the entry.</param>
/// <param name="Message">What is wrong with it.</param>
public sealed record AuditProblem(long Sequence, string Message);
