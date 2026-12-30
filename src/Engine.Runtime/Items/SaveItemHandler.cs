using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Carries out <see cref="SaveItem"/>.</summary>
public sealed class SaveItemHandler : CommandHandler<SaveItem, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        SaveItem command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var item = WithCleanName(command.Item);
        if (string.IsNullOrWhiteSpace(item.Code) || string.IsNullOrWhiteSpace(item.Name))
            throw new RefusedException("item.name-missing", "An item needs a code and a name.");
        moment.Modules.CheckAttributes(item.Attributes);
        if (item.Price < Money.Zero) throw new RefusedException("item.price-invalid", $"The price of {item.Name} is below zero.");

        var sameCode = await transaction.Items.FindByCodeAsync(item.Code, cancel).ConfigureAwait(false);
        if (sameCode is not null && sameCode.ItemId != item.ItemId)
            throw new RefusedException("item.code-used", $"The code {item.Code} already belongs to {sameCode.Name}.");

        var before = await transaction.Items.FindAsync(item.ItemId, cancel).ConfigureAwait(false);
        await transaction.Items.SaveAsync(item, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("item.saved", moment, item, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "item.saved", item.ItemId, new { before, after = item }, cancel).ConfigureAwait(false);
        return item.ItemId;
    }

    /// <summary>An empty second name is none.</summary>
    private static Item WithCleanName(Item item)
    {
        if (item.SecondName is not { } name) return item;
        var attributes = new Dictionary<string, string>(item.Attributes);
        if (string.IsNullOrWhiteSpace(name)) attributes.Remove(ItemAttributes.SecondName);
        else attributes[ItemAttributes.SecondName] = name.Trim();
        return item with { Attributes = attributes };
    }
}
