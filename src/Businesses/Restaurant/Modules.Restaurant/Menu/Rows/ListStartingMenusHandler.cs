using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu.Rows;

internal sealed class ListStartingMenusHandler : IModuleQueryHandler<ListStartingMenus, IReadOnlyList<StartingMenu>>
{
    public string Permission => EnginePermissions.ManageItems;

    public Task<IReadOnlyList<StartingMenu>> HandleAsync(ListStartingMenus query, ModuleContext context, CancellationToken cancel) => Task.FromResult(StartingMenus.All);
}
