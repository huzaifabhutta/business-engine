using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Answers <see cref="ReadItemDescription"/>.</summary>
public sealed class ReadItemDescriptionHandler : QueryHandler<ReadItemDescription, ItemDescription>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override Task<ItemDescription> HandleAsync(
        ReadItemDescription query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        DescriptionReader.RequireAsync(query.ItemId, transaction, cancel);
}
