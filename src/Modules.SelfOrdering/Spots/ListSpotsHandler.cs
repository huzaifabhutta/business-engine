using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

internal sealed class ListSpotsHandler : IModuleQueryHandler<ListSpots, IReadOnlyList<SpotInfo>>
{
    public string Permission => SelfOrderingModule.ManageCodes;

    public async Task<IReadOnlyList<SpotInfo>> HandleAsync(ListSpots query, ModuleContext context, CancellationToken cancel) =>
    [
        .. (await SpotStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false))
            .Select(s => new SpotInfo(s.Spot, new SpotCode(context.BusinessId, context.SiteId, s.Spot.SpotId).Sign(s.Key))),
    ];
}
