using Engine.Contracts.Jobs;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Jobs;

/// <summary>Carries out <see cref="QueueJob"/>.</summary>
public sealed class QueueJobHandler : CommandHandler<QueueJob, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        QueueJob command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var job = await JobRecorder.AddAsync(command, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "job.queued", job.JobId, new { command.Destination, command.Title }, cancel).ConfigureAwait(false);
        return job.JobId;
    }
}
