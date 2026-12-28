using Engine.Contracts.Queries;

namespace Engine.Contracts.Events;

/// <summary>Asks what changed since the last time.</summary>
/// <param name="After">The last number that is known, or null to learn only the latest number.</param>
public sealed record ListChanges(long? After) : IQuery<ChangeList>;
