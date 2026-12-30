using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class ListPlacesHandler : IModuleQueryHandler<ListPlaces, IReadOnlyList<Place>>
{
    public string Permission => EnginePermissions.Prepare;

    public Task<IReadOnlyList<Place>> HandleAsync(ListPlaces query, ModuleContext context, CancellationToken cancel) =>
        PlaceStore.ReadAsync(context.Tables, cancel);
}
