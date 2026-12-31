using Engine.Contracts.Items;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Saves an item, whoever sends it: a person who changes one, or a module that brings many.</summary>
internal static class ItemRules
{
    /// <summary>Checks an item and saves it. The caller records it.</summary>
    /// <param name="item">The item.</param>
    /// <param name="moment">Who sends it, and which modules are on.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What was there before, or null, and what is there now.</returns>
    public static async Task<(Item? Before, Item After)> SaveAsync(Item item, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        item = WithCleanName(item);
        if (string.IsNullOrWhiteSpace(item.Code) || string.IsNullOrWhiteSpace(item.Name))
            throw new RefusedException("item.name-missing", "An item needs a code and a name.");
        moment.Modules.CheckAttributes(item.Attributes);
        if (item.Price < Money.Zero) throw new RefusedException("item.price-invalid", $"The price of {item.Name} is below zero.");

        var sameCode = await transaction.Items.FindByCodeAsync(item.Code, cancel).ConfigureAwait(false);
        if (sameCode is not null && sameCode.ItemId != item.ItemId)
            throw new RefusedException("item.code-used", $"The code {item.Code} already belongs to {sameCode.Name}.");

        var before = await transaction.Items.FindAsync(item.ItemId, cancel).ConfigureAwait(false);
        await transaction.Items.SaveAsync(item, cancel).ConfigureAwait(false);
        return (before, item);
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
