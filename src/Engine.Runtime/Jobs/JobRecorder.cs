using Engine.Contracts.Jobs;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Jobs;

/// <summary>Puts a job in the queue, whoever made it.</summary>
internal static class JobRecorder
{
    public static async Task<Job> AddAsync(QueueJob content, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(content.Destination)) throw new RefusedException("job.destination-missing", "A job needs a destination.");
        if (content.Lines.Count == 0) throw new RefusedException("job.empty", "The job has no lines.");

        var job = await transaction.Jobs.AddAsync(content, moment.Time, moment.Operator.UserId, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("job.queued", moment, job, cancel).ConfigureAwait(false);
        return job;
    }
}
