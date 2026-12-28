using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="EndSupport"/>.</summary>
public sealed class EndSupportHandler : CommandHandler<EndSupport, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(EndSupport command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Online.EndPermissionsAsync(cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "support.ended", null, new { }, cancel).ConfigureAwait(false);
        return true;
    }
}
