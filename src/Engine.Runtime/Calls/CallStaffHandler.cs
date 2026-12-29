using Engine.Contracts.Calls;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Calls;

/// <summary>Carries out <see cref="CallStaff"/>.</summary>
public sealed class CallStaffHandler : ProgramCommandHandler<CallStaff, CustomerCall>
{
    /// <summary>Whoever has waited for so long has called out, or left.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromMinutes(15);

    /// <inheritdoc/>
    protected override async Task<CustomerCall> HandleAsync(CallStaff command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Otherwise the customer would wait for somebody who does not know of it.
        if (!await transaction.Requests.IsOpenAsync(moment.Time, cancel).ConfigureAwait(false))
            throw new RefusedException("call.site-closed", "The staff cannot be called from here at the moment.");
        var known = (await transaction.Calls.ReadAsync(moment.Time, cancel).ConfigureAwait(false))
            .FirstOrDefault(c => !c.IsEnded && (c.Call.Topic, c.Call.Place) == (command.Topic, command.Place));
        var call = known?.Call ?? new CustomerCall(command.CallId, command.Topic, command.Place, command.Attributes, moment.Time, moment.Time + Longest);
        if (known is null) await transaction.Calls.AddAsync(call, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "call.added", call.CallId, new { call.Topic, call.Place, isRepeat = known is not null }, cancel).ConfigureAwait(false);
        return call;
    }
}
