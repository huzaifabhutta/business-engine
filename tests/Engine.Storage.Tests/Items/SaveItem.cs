using Engine.Contracts.Commands;
using Engine.Runtime.Commands;
using Engine.Runtime.Items;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests.Items;

/// <summary>Saves an item, until the real command exists.</summary>
internal sealed record SaveItem(Item Item) : ICommand<bool>;

internal sealed class SaveItemHandler : CommandHandler<SaveItem, bool>
{
    protected override async Task<bool> HandleAsync(
        SaveItem command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Items.SaveAsync(command.Item, cancel);
        return true;
    }
}
