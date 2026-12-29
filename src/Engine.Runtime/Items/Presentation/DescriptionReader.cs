using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Reads what is said about one item now.</summary>
internal static class DescriptionReader
{
    /// <summary>Reads it, also when nobody ever said anything.</summary>
    /// <exception cref="RefusedException">There is no such item.</exception>
    public static async Task<ItemDescription> RequireAsync(Guid itemId, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Items.FindAsync(itemId, cancel).ConfigureAwait(false) is null)
            throw new RefusedException("item.unknown", "This is not in the list of items.");
        return await transaction.Items.ReadDescriptionsAsync(itemId, cancel).ConfigureAwait(false) is [var found] ? found : new ItemDescription(itemId, null, null);
    }
}
