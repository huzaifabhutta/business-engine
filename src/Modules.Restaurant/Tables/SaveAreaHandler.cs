using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Tables;

internal sealed class SaveAreaHandler : IModuleCommandHandler<SaveArea, Guid>
{
    public string Permission => RestaurantModule.ManageTables;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveArea command, ModuleContext context, CancellationToken cancel)
    {
        var area = command.Area with { Name = Names.Clean(command.Area.Name) };
        var plan = await TableStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (plan.Areas.Any(a => a.AreaId != area.AreaId && a.IsActive && area.IsActive && Names.AreSame(a.Name, area.Name)))
            throw new CommandRefusedException("restaurant.name-used", $"There is already an area with the name {area.Name}.");
        if (!area.IsActive && plan.Tables.Any(t => t.AreaId == area.AreaId && t.IsActive))
            throw new CommandRefusedException("restaurant.area-in-use", $"{area.Name} still has tables. Please move or remove them first.");
        await TableStore.SaveAsync(area, context.Tables, cancel).ConfigureAwait(false);
        return area.AreaId;
    }
}
