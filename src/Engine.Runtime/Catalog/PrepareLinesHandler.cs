using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Catalog;

/// <summary>Answers <see cref="PrepareLines"/>.</summary>
public sealed class PrepareLinesHandler : QueryHandler<PrepareLines, IReadOnlyList<SaleLine>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SaleLine>> HandleAsync(PrepareLines query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var catalog = await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
        return [.. query.Choices.Select(c => catalog.CreateLine(c.Choice, c.LineId))];
    }
}
