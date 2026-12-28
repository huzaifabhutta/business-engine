namespace Modules.Restaurant.Menu;

/// <summary>The whole menu.</summary>
/// <param name="Groups">In the order in which they are shown. Hidden ones are included and marked.</param>
/// <param name="Dishes">In the order in which they are shown.</param>
/// <param name="Extras">By name. Those no longer offered are included and marked.</param>
public sealed record MenuContent(IReadOnlyList<MenuGroup> Groups, IReadOnlyList<Dish> Dishes, IReadOnlyList<Extra> Extras);
