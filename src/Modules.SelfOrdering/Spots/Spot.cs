namespace Modules.SelfOrdering.Spots;

/// <summary>A place with a code, such as a table, a seat or the counter.</summary>
/// <param name="SpotId">Its ID.</param>
/// <param name="Name">What guests and staff call it.</param>
/// <param name="Channel">The channel that orders from here get.</param>
/// <param name="Attributes">What is written on orders from here, so that the module of the business knows where they belong.</param>
/// <param name="IsActive">False when nobody can order here.</param>
public sealed record Spot(Guid SpotId, string Name, string Channel, IReadOnlyDictionary<string, string> Attributes, bool IsActive);
