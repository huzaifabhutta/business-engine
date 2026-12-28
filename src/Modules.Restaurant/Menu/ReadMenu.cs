using Engine.Contracts.Queries;

namespace Modules.Restaurant.Menu;

/// <summary>The menu with sizes, extras and prices. The names of the dishes come from the engine's list of items.</summary>
public sealed record ReadMenu : IQuery<MenuContent>;
