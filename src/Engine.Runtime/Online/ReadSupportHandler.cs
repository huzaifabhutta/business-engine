using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ReadSupport"/>.</summary>
public sealed class ReadSupportHandler : QueryHandler<ReadSupport, SupportInfo>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override async Task<SupportInfo> HandleAsync(
        ReadSupport query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) => new(
        (await transaction.Online.FindPermissionAsync(moment.Time, cancel).ConfigureAwait(false))?.EndsAt,
        await transaction.Online.ReadVisitsAsync(cancel).ConfigureAwait(false));
}
