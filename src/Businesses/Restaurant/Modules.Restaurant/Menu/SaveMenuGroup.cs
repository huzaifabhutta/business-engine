using Engine.Contracts.Commands;

namespace Modules.Restaurant.Menu;

/// <summary>Adds a part of the menu, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="Group">The part of the menu.</param>
public sealed record SaveMenuGroup(MenuGroup Group) : ICommand<Guid>;
