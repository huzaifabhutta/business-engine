using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Carries out <see cref="SaveItem"/>.</summary>
public sealed class SaveItemHandler : CommandHandler<SaveItem, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageItems;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        SaveItem command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (before, item) = await ItemRules.SaveAsync(command.Item, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("item.saved", moment, item, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "item.saved", item.ItemId, new { before, after = item }, cancel).ConfigureAwait(false);
        return item.ItemId;
    }
}
