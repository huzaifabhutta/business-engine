using Engine.Contracts.Calls;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Calls;

/// <summary>Carries out <see cref="EndCall"/>.</summary>
public sealed class EndCallHandler : CommandHandler<EndCall, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(EndCall command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Two people must not both walk there.
        if (!await transaction.Calls.EndAsync(command.CallId, moment.Time, cancel).ConfigureAwait(false))
            throw new RefusedException("call.ended", "Somebody already takes care of this.");
        await transaction.Events.AddAsync("call.ended", moment, command, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "call.ended", command.CallId, new { }, cancel).ConfigureAwait(false);
        return true;
    }
}
