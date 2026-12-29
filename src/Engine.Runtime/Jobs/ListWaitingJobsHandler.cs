using Engine.Contracts.Jobs;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Jobs;

/// <summary>Answers <see cref="ListWaitingJobs"/>.</summary>
public sealed class ListWaitingJobsHandler : QueryHandler<ListWaitingJobs, IReadOnlyList<JobInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<JobInfo>> HandleAsync(
        ListWaitingJobs query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [
            .. (await transaction.Jobs.ReadWaitingAsync(DateTimeOffset.MinValue, cancel).ConfigureAwait(false))
                .Where(t => query.Destination is null || t.Content.Destination == query.Destination)
                .Select(t => new JobInfo(t.JobId, t.Content, t.State, t.QueuedAt)),
        ];
}
