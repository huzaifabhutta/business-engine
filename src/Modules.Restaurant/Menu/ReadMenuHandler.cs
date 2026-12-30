using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu;

internal sealed class ReadMenuHandler : IModuleQueryHandler<ReadMenu, MenuContent>
{
    public string Permission => EnginePermissions.Prepare;

    public async Task<MenuContent> HandleAsync(ReadMenu query, ModuleContext context, CancellationToken cancel) => new(
        await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false),
        await MenuStore.ReadDishesAsync(context.Tables, cancel).ConfigureAwait(false),
        await MenuStore.ReadExtrasAsync(context.Tables, cancel).ConfigureAwait(false));
}
