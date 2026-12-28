using Engine.Contracts.Commands;

namespace Modules.Restaurant.Tables;

/// <summary>Adds an area, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="Area">The area.</param>
public sealed record SaveArea(Area Area) : ICommand<Guid>;
