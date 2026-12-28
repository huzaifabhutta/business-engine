namespace Engine.Contracts.Modules;

/// <summary>The engine versions that a module was tested with.</summary>
/// <param name="From">The first version.</param>
/// <param name="To">The last version.</param>
public sealed record EngineVersionRange(int From, int To);
