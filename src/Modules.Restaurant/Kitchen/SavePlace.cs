using Engine.Contracts.Commands;

namespace Modules.Restaurant.Kitchen;

/// <summary>Adds a place, or changes the one with the same ID. Takes over parts of the menu from other places. Returns that ID.</summary>
/// <param name="Place">The place.</param>
public sealed record SavePlace(Place Place) : ICommand<Guid>;
