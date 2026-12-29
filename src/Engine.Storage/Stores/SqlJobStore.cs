using System.Text.Json;
using Engine.Contracts.Jobs;
using Engine.Runtime.Jobs;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlJobStore(SqlScope scope) : IJobStore
{
    public async Task<Job> AddAsync(QueueJob content, DateTimeOffset queuedAt, Guid userId, CancellationToken cancel)
    {
        var job = new Job(scope.Ids.Create(), content, JobState.Waiting, queuedAt, userId);
        await SaveAsync(job, cancel).ConfigureAwait(false);
        return job;
    }

    public Task SaveAsync(Job job, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO jobs (job_id, business_id, site_id, destination, title, lines_json, state, queued_at, user_id)
        VALUES (@id, @business, @site, @destination, @title, @lines, @state, @at, @user)
        ON CONFLICT (job_id) DO UPDATE SET state = excluded.state
        """,
        cancel, ("id", job.JobId), ("business", scope.BusinessId), ("site", scope.SiteId), ("destination", job.Content.Destination),
        ("title", job.Content.Title), ("lines", JsonSerializer.Serialize(job.Content.Lines, EngineJson.Options)),
        ("state", job.State.ToString()), ("at", SqlText.From(job.QueuedAt)), ("user", job.UserId));

    public async Task<Job?> FindAsync(Guid jobId, CancellationToken cancel) =>
        (await ReadWhereAsync("job_id = @id", cancel, ("id", jobId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<Job>> ReadWaitingAsync(DateTimeOffset since, CancellationToken cancel) =>
        await ReadWhereAsync("state <> 'Printed' AND queued_at >= @since", cancel, ("since", SqlText.From(since))).ConfigureAwait(false);

    private Task<List<Job>> ReadWhereAsync(string condition, CancellationToken cancel, params (string, object?)[] values) => scope.Session.QueryAsync(
        $"""
        SELECT job_id, destination, title, lines_json, state, queued_at, user_id FROM jobs
        WHERE business_id = @business AND site_id = @site AND {condition} ORDER BY queued_at, job_id
        """,
        r => new Job(
            r.GetGuid(0), new QueueJob(r.GetString(1), r.GetString(2), JsonSerializer.Deserialize<List<JobLine>>(r.GetString(3), EngineJson.Options)!),
            r.GetEnum<JobState>(4), SqlText.ToTime(r.GetString(5)), r.GetGuid(6)),
        cancel, [("business", scope.BusinessId), ("site", scope.SiteId), .. values]);
}
