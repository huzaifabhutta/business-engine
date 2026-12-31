using Engine.Contracts.Health;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Health;

/// <summary>Answers <see cref="ReadHealth"/>.</summary>
public sealed class ReadHealthHandler : QueryHandler<ReadHealth, SiteHealth>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<SiteHealth> HandleAsync(ReadHealth query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var condition = await transaction.Health.ReadAsync(cancel).ConfigureAwait(false);
        return new SiteHealth(condition.FindWarnings(moment.Time), condition.Computer?.BackupProblem);
    }
}
