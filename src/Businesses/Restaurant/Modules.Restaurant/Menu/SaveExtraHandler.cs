using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu;

internal sealed class SaveExtraHandler : IModuleCommandHandler<SaveExtra, Guid>
{
    public string Permission => EnginePermissions.ManageItems;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveExtra command, ModuleContext context, CancellationToken cancel)
    {
        var extra = command.Extra with { Name = Names.Clean(command.Extra.Name), GroupIds = [.. command.Extra.GroupIds.Distinct()] };
        Prices.Check(extra.Price);
        var groups = await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false);
        if (extra.GroupIds.Except(groups.Select(g => g.GroupId)).Any())
            throw new CommandRefusedException("restaurant.group-unknown", "This part of the menu does not exist.");
        var others = await MenuStore.ReadExtrasAsync(context.Tables, cancel).ConfigureAwait(false);
        if (others.Any(e => e.ExtraId != extra.ExtraId && e.IsActive && extra.IsActive && Names.AreSame(e.Name, extra.Name)))
            throw new CommandRefusedException("restaurant.name-used", $"There is already an extra with the name {extra.Name}.");
        context.Changes.Note(others.FirstOrDefault(e => e.ExtraId == extra.ExtraId) is { } before ? Describe(before, groups) : null, Describe(extra, groups));
        await MenuStore.SaveAsync(extra, context.Tables, cancel).ConfigureAwait(false);
        return extra.ExtraId;
    }

    private static object Describe(Extra extra, IReadOnlyList<MenuGroup> groups) =>
        new { extra.Name, extra.Price, extra.IsActive, groups = groups.Where(g => extra.GroupIds.Contains(g.GroupId)).Select(g => g.Name) };
}
