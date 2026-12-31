using Engine.Contracts.Commands;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>
/// Adds and changes dishes, sizes and parts of the menu, all at once. It is refused as long as one row is wrong. Nothing is ever
/// removed: whatever is not in the rows stays as it is.
/// </summary>
/// <param name="Rows">The rows of the file without empty ones.</param>
public sealed record ImportMenu(IReadOnlyList<MenuRow> Rows) : ICommand<MenuCheck>;
