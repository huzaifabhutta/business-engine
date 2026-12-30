using Engine.Contracts.Modules;

namespace Modules.Restaurant.Costs;

internal sealed class ReadCostsHandler : IModuleQueryHandler<ReadCosts, IReadOnlyList<SizeCost>>
{
    public string Permission => RestaurantModule.ManageCosts;

    public async Task<IReadOnlyList<SizeCost>> HandleAsync(ReadCosts query, ModuleContext context, CancellationToken cancel) =>
        [.. (await CostStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false)).Select(c => new SizeCost(c.Key, c.Value))];
}
