namespace Engine.Runtime.Online;

/// <summary>What an owner sees about support.</summary>
/// <param name="AllowedUntil">When the permission ends, or null when there is none.</param>
/// <param name="Visits">The last visits, the newest first.</param>
public sealed record SupportInfo(DateTimeOffset? AllowedUntil, IReadOnlyList<SupportVisit> Visits);
