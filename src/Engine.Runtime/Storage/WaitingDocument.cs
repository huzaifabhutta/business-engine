namespace Engine.Runtime.Storage;

/// <summary>A document that can be sent to the tax authority.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="StationCode">Where it was made.</param>
/// <param name="Reason">What prevented sending the last time, or null.</param>
public sealed record WaitingDocument(Guid DocumentId, string StationCode, string? Reason);
