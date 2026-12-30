namespace Engine.Contracts.Settings;

/// <summary>Something that a business can use or do without.</summary>
/// <param name="Name">The name of a module, of a part of a module such as "shop.fitting", or of a part of the engine.</param>
/// <param name="IsModule">Whether it is a whole module.</param>
/// <param name="IsOn">Whether the business uses it.</param>
/// <param name="StillOpen">What is still going on in it, at most twenty. Until that is finished, it cannot be switched off.</param>
public sealed record PartInfo(string Name, bool IsModule, bool IsOn, IReadOnlyList<string> StillOpen);
