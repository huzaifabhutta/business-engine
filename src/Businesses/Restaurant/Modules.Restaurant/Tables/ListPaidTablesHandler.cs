using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Tables;

internal sealed class ListPaidTablesHandler : IModuleQueryHandler<ListPaidTables, IReadOnlyList<PaidTable>>
{
    public string Permission => EnginePermissions.TakeOrders;

    public Task<IReadOnlyList<PaidTable>> HandleAsync(ListPaidTables query, ModuleContext context, CancellationToken cancel) =>
        PaidTableStore.ReadAsync(context.Time, context.Tables, cancel);
}
