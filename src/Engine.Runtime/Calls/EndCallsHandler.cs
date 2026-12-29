using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Calls;

/// <summary>Carries out <see cref="EndCalls"/>.</summary>
public sealed class EndCallsHandler : ProgramCommandHandler<EndCalls, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(EndCalls command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var ended = 0;
        foreach (var id in command.CallIds)
        {
            if (await transaction.Calls.EndAsync(id, moment.Time, cancel).ConfigureAwait(false)) ended++;
        }

        await transaction.Audit.AddAsync(moment.Context, "calls.ended", null, new { command.CallIds, ended }, cancel).ConfigureAwait(false);
        return ended;
    }
}
