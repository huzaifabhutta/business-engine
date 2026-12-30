using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Answers <see cref="ListItems"/>.</summary>
public sealed class ListItemsHandler : QueryHandler<ListItems, IReadOnlyList<ItemInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Prepare;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<ItemInfo>> HandleAsync(
        ListItems query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [.. (await transaction.Items.ReadActiveAsync(cancel).ConfigureAwait(false)).Select(FindItemsHandler.ToInfo)];
}
