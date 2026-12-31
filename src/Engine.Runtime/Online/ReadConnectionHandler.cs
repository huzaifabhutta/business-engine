using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ReadConnection"/>.</summary>
public sealed class ReadConnectionHandler : QueryHandler<ReadConnection, ConnectionInfo>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override async Task<ConnectionInfo> HandleAsync(ReadConnection query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var code = await transaction.Online.FindConnectionCodeAsync(cancel).ConfigureAwait(false);
        return new ConnectionInfo(
            await transaction.Online.IsConnectedAsync(cancel).ConfigureAwait(false), await transaction.Online.HasRecordsAsync(cancel).ConfigureAwait(false),
            code is { UsedKeyHash: null } && code.EndsAt > moment.Time ? code.EndsAt : null);
    }
}
