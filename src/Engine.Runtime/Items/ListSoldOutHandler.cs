using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Answers <see cref="ListSoldOut"/>.</summary>
public sealed class ListSoldOutHandler : QueryHandler<ListSoldOut, IReadOnlyList<SoldOutInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Prepare;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SoldOutInfo>> HandleAsync(
        ListSoldOut query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [.. (await transaction.Items.ReadSoldOutAsync(moment.Time, cancel).ConfigureAwait(false)).Select(s => new SoldOutInfo(s.ItemId, s.VariantId, s.EndsAt))];
}
