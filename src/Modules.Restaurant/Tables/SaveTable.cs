using Engine.Contracts.Commands;

namespace Modules.Restaurant.Tables;

/// <summary>Adds a table, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="Table">The table.</param>
public sealed record SaveTable(Table Table) : ICommand<Guid>;
