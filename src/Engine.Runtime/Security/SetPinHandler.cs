using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Security;

/// <summary>Carries out <see cref="SetPin"/>.</summary>
/// <param name="hasher">Makes the hash that is stored.</param>
public sealed class SetPinHandler(PinHasher hasher) : CommandHandler<SetPin, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(SetPin command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.UserId != moment.Operator.UserId) moment.Require(EnginePermissions.ChangeSettings);
        if (moment.Settings.Staff.All(s => s.UserId != command.UserId))
            throw new RefusedException("staff.unknown", "This person does not work at the site.");

        await transaction.Staff.SavePinAsync(command.UserId, hasher.Hash(command.Pin), cancel).ConfigureAwait(false);
        await transaction.Staff.EndSessionsAsync(command.UserId, null, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "staff.pin-changed", command.UserId, new { }, cancel).ConfigureAwait(false);
        return true;
    }
}
