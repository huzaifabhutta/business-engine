using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Tables;

/// <summary>What every change of tables must respect, whichever way it comes.</summary>
internal static class TableRules
{
    private const int MostSeats = 500;

    /// <summary>Cleans the name and refuses impossible seats.</summary>
    public static Table Clean(Table table) => table.Seats is >= 1 and <= MostSeats
        ? table with { Name = Names.Clean(table.Name) }
        : throw new CommandRefusedException("restaurant.seats-invalid", $"A table has 1 to {MostSeats} seats.");

    /// <summary>Waiters call a table by its name only, so it must be the only one in the whole restaurant.</summary>
    public static void CheckNames(IEnumerable<Table> tables)
    {
        if (tables.Where(t => t.IsActive).GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(n => n.Count() > 1) is { } used)
            throw new CommandRefusedException("restaurant.name-used", $"There is already a table with the name {used.Key}.");
    }

    /// <summary>Guests who sit at a table must be found again, so it stays until they paid.</summary>
    public static async Task CheckUnusedAsync(IReadOnlyCollection<Table> leaving, ModuleContext context, CancellationToken cancel)
    {
        if (leaving.Count == 0) return;
        var used = (await context.Orders.ReadAsync(cancel).ConfigureAwait(false)).SelectMany(o => OrderTables.Of(o.Content)).ToHashSet();
        if (leaving.FirstOrDefault(t => used.Contains(t.TableId)) is { } table)
            throw new CommandRefusedException("restaurant.table-in-use", $"Table {table.Name} has an open order. Finish or move the order first.");
    }

    /// <summary>Refuses a room in which something stands in the way.</summary>
    public static void CheckRoom(IReadOnlyList<Table> tables, IReadOnlyList<RoomPart> parts)
    {
        if (Room.FindProblem(tables, parts) is not { } problem) return;
        throw problem.Other is { } other
            ? new CommandRefusedException("restaurant.room-overlap", $"{problem.Name} and {other} are too close to each other.")
            : new CommandRefusedException("restaurant.room-outside", $"{problem.Name} is outside the room.");
    }
}
