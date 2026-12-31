using Engine.Contracts.Queries;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>Finds out what <see cref="ImportMenu"/> would do with the same rows. It changes nothing.</summary>
/// <param name="Rows">The rows of the file without empty ones.</param>
public sealed record CheckMenuRows(IReadOnlyList<MenuRow> Rows) : IQuery<MenuCheck>;
