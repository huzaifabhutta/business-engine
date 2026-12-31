using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu;

internal sealed class SaveDishHandler : IModuleCommandHandler<SaveDish, Guid>
{
    public string Permission => EnginePermissions.ManageItems;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveDish command, ModuleContext context, CancellationToken cancel)
    {
        var dish = Check(command.Dish);
        var groups = await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false);
        if (groups.All(g => g.GroupId != dish.GroupId)) throw new CommandRefusedException("restaurant.group-unknown", "This part of the menu does not exist.");
        foreach (var size in dish.Sizes)
        {
            if (await MenuStore.FindOwnerAsync(size.SizeId, context.Tables, cancel).ConfigureAwait(false) is { } owner && owner != dish.ItemId)
                throw new CommandRefusedException("restaurant.size-of-other-dish", "This size belongs to another item.");
        }

        var before = (await MenuStore.ReadDishesAsync(context.Tables, cancel).ConfigureAwait(false)).FirstOrDefault(d => d.ItemId == dish.ItemId);
        context.Changes.Note(before is null ? null : Describe(before, groups), Describe(dish, groups));
        await MenuStore.SaveAsync(dish, context.BusinessDate, context.Tables, cancel).ConfigureAwait(false);
        return dish.ItemId;
    }

    private static object Describe(Dish dish, IReadOnlyList<MenuGroup> groups) =>
        new { dish.ItemId, group = groups.First(g => g.GroupId == dish.GroupId).Name, dish.IsActive, dish.Sizes };

    private static Dish Check(Dish dish)
    {
        if (dish.Sizes.Count == 0) throw new CommandRefusedException("restaurant.size-missing", "Enter at least one price.");
        if (dish.Sizes.DistinctBy(s => s.SizeId).Count() != dish.Sizes.Count)
            throw new CommandRefusedException("restaurant.size-repeated", "Two sizes have the same ID.");
        foreach (var size in dish.Sizes) Prices.Check(size.Price);
        if (dish.Sizes.Count == 1 && string.IsNullOrWhiteSpace(dish.Sizes[0].Name)) return dish with { Sizes = [dish.Sizes[0] with { Name = null }] };

        var sizes = dish.Sizes.Select(s => s with { Name = Names.Clean(s.Name ?? string.Empty) }).ToArray();
        return sizes.DistinctBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Count() == sizes.Length
            ? dish with { Sizes = sizes }
            : throw new CommandRefusedException("restaurant.name-used", "Two sizes have the same name.");
    }
}
