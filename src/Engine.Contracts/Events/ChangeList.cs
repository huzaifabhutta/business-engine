namespace Engine.Contracts.Events;

/// <summary>What changed at a site.</summary>
/// <param name="NodeId">The computer that counts. If it is another one than before, the screen must load everything again.</param>
/// <param name="Latest">The number of the newest event, or 0.</param>
/// <param name="Changes">At most 200, in order. If the last one is not the latest, there are more.</param>
public sealed record ChangeList(Guid NodeId, long Latest, IReadOnlyList<ChangeInfo> Changes);
