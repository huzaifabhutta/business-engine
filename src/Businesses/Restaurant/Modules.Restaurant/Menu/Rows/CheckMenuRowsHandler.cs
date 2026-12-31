using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu.Rows;

internal sealed class CheckMenuRowsHandler : IModuleQueryHandler<CheckMenuRows, MenuCheck>
{
    public string Permission => EnginePermissions.ManageItems;

    public async Task<MenuCheck> HandleAsync(CheckMenuRows query, ModuleContext context, CancellationToken cancel) =>
        (await MenuPlan.MakeAsync(query.Rows, context, cancel).ConfigureAwait(false)).Check;
}
