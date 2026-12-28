using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Security;

/// <summary>Carries out <see cref="SignOut"/>.</summary>
public sealed class SignOutHandler : CommandHandler<SignOut, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(SignOut command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Staff.EndSessionsAsync(moment.Operator.UserId, moment.Device.DeviceId, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "staff.sign-out", moment.Operator.UserId, new { }, cancel).ConfigureAwait(false);
        return true;
    }
}
