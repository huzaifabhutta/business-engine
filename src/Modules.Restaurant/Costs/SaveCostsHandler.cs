using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Costs;

internal sealed class SaveCostsHandler : IModuleCommandHandler<SaveCosts, Guid>
{
    public string Permission => RestaurantModule.ManageCosts;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveCosts command, ModuleContext context, CancellationToken cancel)
    {
        foreach (var size in command.Costs)
        {
            if (size.Cost is { } cost) Prices.Check(cost);
            if (await MenuStore.FindOwnerAsync(size.SizeId, context.Tables, cancel).ConfigureAwait(false) != command.ItemId)
                throw new CommandRefusedException("restaurant.size-of-other-dish", "This size belongs to another item.");
            await CostStore.SaveAsync(size, context.Tables, cancel).ConfigureAwait(false);
        }

        return command.ItemId;
    }
}
