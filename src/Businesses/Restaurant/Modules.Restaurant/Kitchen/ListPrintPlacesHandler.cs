using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class ListPrintPlacesHandler : IModuleQueryHandler<ListPrintPlaces, IReadOnlyList<string>>
{
    public string Permission => EnginePermissions.ManageDevices;

    public async Task<IReadOnlyList<string>> HandleAsync(ListPrintPlaces query, ModuleContext context, CancellationToken cancel) =>
        [.. (await PlaceStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false)).Where(p => p.IsActive && KitchenSender.Prints(p, context)).Select(p => p.Name)];
}
