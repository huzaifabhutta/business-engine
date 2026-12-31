using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Tables;

internal sealed class ListTablesHandler : IModuleQueryHandler<ListTables, TablePlan>
{
    public string Permission => EnginePermissions.TakeOrders;

    public Task<TablePlan> HandleAsync(ListTables query, ModuleContext context, CancellationToken cancel) => TableStore.ReadAsync(context.Tables, cancel);
}
