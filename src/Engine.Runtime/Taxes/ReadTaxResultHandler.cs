using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Answers <see cref="ReadTaxResult"/>.</summary>
public sealed class ReadTaxResultHandler : QueryHandler<ReadTaxResult, TaxResult>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<TaxResult> HandleAsync(ReadTaxResult query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        await transaction.Documents.FindTaxResultAsync(query.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("tax.document-unknown", "Only a completed sale or return is sent to the tax authority.");
}
