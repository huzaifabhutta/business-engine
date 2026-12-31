namespace Engine.Contracts.Activity;

/// <summary>A part of the activity log.</summary>
/// <param name="Entries">The newest first.</param>
/// <param name="Next">Asks for older entries, or null when there are none.</param>
public sealed record ActivityPage(IReadOnlyList<ActivityInfo> Entries, string? Next);
