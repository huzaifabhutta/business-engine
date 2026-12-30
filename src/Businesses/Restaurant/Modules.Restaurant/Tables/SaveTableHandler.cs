using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Tables;

internal sealed class SaveTableHandler : IModuleCommandHandler<SaveTable, Guid>
{
    public string Permission => RestaurantModule.ManageTables;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveTable command, ModuleContext context, CancellationToken cancel)
    {
        var table = TableRules.Clean(command.Table);
        var plan = await TableStore.ReadSavedAsync(context.Tables, cancel).ConfigureAwait(false);
        if (table.IsActive && !plan.Areas.Any(a => a.AreaId == table.AreaId && a.IsActive))
            throw new CommandRefusedException("restaurant.area-unknown", "This area does not exist.");

        Table[] others = [.. plan.Tables.Where(t => t.TableId != table.TableId)];
        if (table.IsActive) TableRules.CheckNames([.. others, table]);
        else await TableRules.CheckUnusedAsync([table], context, cancel).ConfigureAwait(false);
        await TableStore.SaveAsync(FindPlace(table, others, plan), context.Tables, cancel).ConfigureAwait(false);
        return table.TableId;
    }

    /// <summary>Whoever only changes a name or the seats does not want to move the table, unless it no longer fits there.</summary>
    private static Table FindPlace(Table table, Table[] others, TablePlan plan)
    {
        if (!table.IsActive) return table;
        Table[] neighbours = [.. others.Where(t => t.IsActive && t.AreaId == table.AreaId)];
        RoomPart[] parts = [.. plan.Parts.Where(p => p.AreaId == table.AreaId)];
        if (table.Place is not null)
        {
            TableRules.CheckRoom([.. neighbours, table], parts);
            return table;
        }

        var before = plan.Tables.FirstOrDefault(t => t.TableId == table.TableId && t.AreaId == table.AreaId && t.IsActive);
        var same = table with { Place = before?.Place };
        return Room.FindProblem([.. neighbours, same], parts) is null ? same : table;
    }
}
