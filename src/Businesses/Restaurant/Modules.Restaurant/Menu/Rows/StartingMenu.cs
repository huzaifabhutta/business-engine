namespace Modules.Restaurant.Menu.Rows;

/// <summary>A menu that a new restaurant can begin with.</summary>
/// <param name="Name">What the screens call it by, such as "karahi".</param>
/// <param name="Rows">What <see cref="ImportMenu"/> takes. The prices are only examples.</param>
public sealed record StartingMenu(string Name, IReadOnlyList<MenuRow> Rows);
