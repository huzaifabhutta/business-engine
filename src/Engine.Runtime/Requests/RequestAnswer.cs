namespace Engine.Runtime.Requests;

/// <summary>What the staff of a site said to a request.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="IsAccepted">Whether they will make it.</param>
/// <param name="Reason">Why not. The customer reads it.</param>
public sealed record RequestAnswer(Guid OrderId, bool IsAccepted, string? Reason);
