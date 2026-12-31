using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Costs;

internal sealed class SaveCostsHandler : IModuleCommandHandler<SaveCosts, Guid>
{
    public string Permission => RestaurantModule.ManageCosts;

    public bool ChangesSettings => true;

    public bool IsPrivate => true;

    public async Task<Guid> HandleAsync(SaveCosts command, ModuleContext context, CancellationToken cancel)
    {
        var sizes = (await MenuStore.ReadDishesAsync(context.Tables, cancel).ConfigureAwait(false)).FirstOrDefault(d => d.ItemId == command.ItemId)?.Sizes ?? [];
        var before = await CostStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        foreach (var size in command.Costs)
        {
            if (size.Cost is { } cost) Prices.Check(cost);
            if (await MenuStore.FindOwnerAsync(size.SizeId, context.Tables, cancel).ConfigureAwait(false) != command.ItemId)
                throw new CommandRefusedException("restaurant.size-of-other-dish", "This size belongs to another item.");
            await CostStore.SaveAsync(size, context.Tables, cancel).ConfigureAwait(false);
        }

        var now = await CostStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        context.Changes.Note(Describe(before), Describe(now));
        return command.ItemId;

        object Describe(IReadOnlyDictionary<Guid, decimal> costs) =>
            new { command.ItemId, sizes = sizes.Select(s => new { s.SizeId, s.Name, cost = costs.TryGetValue(s.SizeId, out var cost) ? cost : (decimal?)null }) };
    }
}
