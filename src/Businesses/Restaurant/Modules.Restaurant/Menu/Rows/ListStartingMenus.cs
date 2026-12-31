using Engine.Contracts.Queries;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>The menus that a new restaurant can begin with, instead of an empty page.</summary>
public sealed record ListStartingMenus : IQuery<IReadOnlyList<StartingMenu>>;
