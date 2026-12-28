namespace Engine.Contracts.Modules;

/// <summary>Stored and synced by the engine, but only the module knows what it means.</summary>
/// <param name="Name">The attribute's name.</param>
/// <param name="Kind">What it can hold.</param>
/// <param name="Choices">The allowed values of a choice.</param>
public sealed record AttributeDefinition(string Name, AttributeKind Kind, IReadOnlyList<string>? Choices);
