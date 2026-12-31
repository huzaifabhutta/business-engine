using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu.Rows;

internal sealed class ImportMenuHandler : IModuleCommandHandler<ImportMenu, MenuCheck>
{
    public string Permission => EnginePermissions.ManageItems;

    public bool ChangesSettings => true;

    public async Task<MenuCheck> HandleAsync(ImportMenu command, ModuleContext context, CancellationToken cancel)
    {
        var plan = await MenuPlan.MakeAsync(command.Rows, context, cancel).ConfigureAwait(false);
        if (plan.Check.Problems.Count > 0)
            throw new CommandRefusedException("restaurant.import-wrong", $"{plan.Check.Problems.Count} cells have to be corrected first.");
        foreach (var group in plan.Groups) await MenuStore.SaveAsync(group, context.BusinessDate, context.Tables, cancel).ConfigureAwait(false);
        await context.Items.SaveAsync([.. plan.Dishes.Where(d => d.IsItemChanged).Select(d => d.Item)], cancel).ConfigureAwait(false);
        await MenuStore.SaveAsync([.. plan.Dishes.Select(d => d.Dish)], context.BusinessDate, context.Tables, cancel).ConfigureAwait(false);
        var (before, now) = plan.Describe();
        context.Changes.Note(before, now);
        return plan.Check;
    }
}
