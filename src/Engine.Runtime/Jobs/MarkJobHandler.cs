using Engine.Contracts.Jobs;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Jobs;

/// <summary>Carries out <see cref="MarkJob"/>.</summary>
public sealed class MarkJobHandler : CommandHandler<MarkJob, JobState>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<JobState> HandleAsync(
        MarkJob command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var job = await transaction.Jobs.FindAsync(command.JobId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("job.unknown", "This job does not exist.");

        // Going back would hide that a copy may already be in someone's hands.
        if (command.State <= job.State)
            throw new RefusedException("job.state-impossible", $"A job cannot go from {job.State} to {command.State}.");

        await transaction.Jobs.SaveAsync(job with { State = command.State }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("job.marked", moment, new { job.JobId, command.State }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "job.marked", job.JobId, new { command.State }, cancel).ConfigureAwait(false);
        return command.State;
    }
}
