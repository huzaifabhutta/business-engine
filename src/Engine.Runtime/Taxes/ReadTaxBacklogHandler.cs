using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Answers <see cref="ReadTaxBacklog"/>.</summary>
public sealed class ReadTaxBacklogHandler : QueryHandler<ReadTaxBacklog, TaxBacklog>
{
    private const int Most = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageTax;

    /// <inheritdoc/>
    protected override async Task<TaxBacklog> HandleAsync(ReadTaxBacklog query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var undecided = await transaction.Tax.ListAsync([TaxStatus.Rejected, TaxStatus.Uncertain], Most, cancel).ConfigureAwait(false);
        var waiting = await transaction.Tax.ListAsync([TaxStatus.Pending], Most, cancel).ConfigureAwait(false);
        return new TaxBacklog(
            moment.Settings.Submission is not null, await transaction.Tax.CountWaitingAsync(cancel).ConfigureAwait(false), [.. undecided, .. waiting]);
    }
}
