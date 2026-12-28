using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Kitchen;

internal sealed class SavePlaceHandler : IModuleCommandHandler<SavePlace, Guid>
{
    public string Permission => RestaurantModule.ManageTables;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SavePlace command, ModuleContext context, CancellationToken cancel)
    {
        var place = command.Place with { Name = Names.Clean(command.Place.Name), GroupIds = [.. command.Place.GroupIds.Distinct()] };
        if (place is { HasScreen: false, HasPrinter: false })
            throw new CommandRefusedException("restaurant.place-silent", "A place needs a screen or a printer. Otherwise nobody there sees an order.");
        if (!place.IsActive && place.GroupIds.Count > 0)
            throw new CommandRefusedException("restaurant.place-in-use", "Please choose another place for these parts of the menu first.");

        var groups = await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false);
        if (place.GroupIds.Except(groups.Select(g => g.GroupId)).Any())
            throw new CommandRefusedException("restaurant.group-unknown", "This part of the menu does not exist.");
        var others = await PlaceStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (others.Any(p => p.PlaceId != place.PlaceId && p.IsActive && place.IsActive && Names.AreSame(p.Name, place.Name)))
            throw new CommandRefusedException("restaurant.name-used", $"There is already a place with the name {place.Name}.");
        await PlaceStore.SaveAsync(place, context.Tables, cancel).ConfigureAwait(false);
        return place.PlaceId;
    }
}
