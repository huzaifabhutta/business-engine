namespace Engine.Contracts.Events;

/// <summary>Tells a screen that something changed. What changed must be asked, so that permissions are checked.</summary>
/// <param name="Sequence">The number of the event.</param>
/// <param name="Type">What happened, for example "order.placed".</param>
public sealed record ChangeInfo(long Sequence, string Type);
