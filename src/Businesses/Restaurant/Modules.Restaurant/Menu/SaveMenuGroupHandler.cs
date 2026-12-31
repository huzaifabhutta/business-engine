using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Menu;

internal sealed class SaveMenuGroupHandler : IModuleCommandHandler<SaveMenuGroup, Guid>
{
    public string Permission => EnginePermissions.ManageItems;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(SaveMenuGroup command, ModuleContext context, CancellationToken cancel)
    {
        var group = command.Group with
        {
            Name = Names.Clean(command.Group.Name),
            SecondName = string.IsNullOrWhiteSpace(command.Group.SecondName) ? null : Names.Clean(command.Group.SecondName),
        };
        var others = await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false);
        if (others.Any(g => g.GroupId != group.GroupId && g.IsActive && group.IsActive && Names.AreSame(g.Name, group.Name)))
            throw new CommandRefusedException("restaurant.name-used", $"The menu already has {group.Name}.");
        context.Changes.Note(others.FirstOrDefault(g => g.GroupId == group.GroupId), group);
        await MenuStore.SaveAsync(group, context.BusinessDate, context.Tables, cancel).ConfigureAwait(false);
        return group.GroupId;
    }
}
