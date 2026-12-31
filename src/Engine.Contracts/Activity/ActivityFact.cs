namespace Engine.Contracts.Activity;

/// <summary>One value of an entry. Amounts and times are written as in the API.</summary>
/// <param name="Name">What it is, such as "price".</param>
/// <param name="Of">Which part it belongs to, such as the name of a line or a size. Null when there is only one.</param>
/// <param name="Before">What it was before. Null when there was nothing, or when the entry does not say.</param>
/// <param name="Now">What it is since then. Null when it was removed.</param>
public sealed record ActivityFact(string Name, string? Of, string? Before, string? Now);
