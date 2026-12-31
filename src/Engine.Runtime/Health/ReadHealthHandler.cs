using Engine.Contracts.Health;
using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Runtime.Licences;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Health;

/// <summary>Answers <see cref="ReadHealth"/>.</summary>
/// <param name="licences">Knows the licence, or null if this program asks for none.</param>
public sealed class ReadHealthHandler(LicenceGuard? licences) : QueryHandler<ReadHealth, SiteHealth>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<SiteHealth> HandleAsync(ReadHealth query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var condition = await transaction.Health.ReadAsync(cancel).ConfigureAwait(false);
        var licence = licences is null ? null : await licences.ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
        condition = condition with { Licence = licence?.State ?? LicenceState.NotNeeded };
        return new SiteHealth(condition.FindWarnings(moment.Time), condition.Computer?.BackupProblem) { LicensedUntil = licence?.ValidUntil };
    }
}
