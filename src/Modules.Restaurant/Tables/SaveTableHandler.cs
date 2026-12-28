using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Tables;

internal sealed class SaveTableHandler : IModuleCommandHandler<SaveTable, Guid>
{
    private const int MostSeats = 500;

    public string Permission => RestaurantModule.ManageTables;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveTable command, ModuleContext context, CancellationToken cancel)
    {
        var table = command.Table with { Name = Names.Clean(command.Table.Name) };
        if (table.Seats is < 1 or > MostSeats)
            throw new CommandRefusedException("restaurant.seats-invalid", $"A table has 1 to {MostSeats} seats.");
        var plan = await TableStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (table.IsActive && !plan.Areas.Any(a => a.AreaId == table.AreaId && a.IsActive))
            throw new CommandRefusedException("restaurant.area-unknown", "This area does not exist.");

        // Waiters call a table by its name only, so it must be the only one in the whole restaurant.
        if (plan.Tables.Any(t => t.TableId != table.TableId && t.IsActive && table.IsActive && Names.AreSame(t.Name, table.Name)))
            throw new CommandRefusedException("restaurant.name-used", $"There is already a table with the name {table.Name}.");
        await TableStore.SaveAsync(table, context.Tables, cancel).ConfigureAwait(false);
        return table.TableId;
    }
}
