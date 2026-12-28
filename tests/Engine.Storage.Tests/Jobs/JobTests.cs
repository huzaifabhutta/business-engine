using Engine.Contracts.Commands;
using Engine.Contracts.Jobs;
using Engine.Runtime.Commands;
using Engine.Runtime.Jobs;
using Engine.Runtime.Storage;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Jobs;

public sealed class JobTests(PostgresServer server)
{
    private static readonly QueueJob Example = new("back room", "Order 7", [new JobLine(2, "چائے", "no sugar"), new JobLine(null, "Hurry", null)]);

    [Theory]
    [OnEachDatabase]
    public async Task Jobs_wait_until_they_are_printed_also_after_a_restart(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var first = await till.SendAsync(new QueueJob("front", "Order 6", [new JobLine(1, "Tea", null)]));
        till.Site.Time.Now += TimeSpan.FromSeconds(1);
        var second = await till.SendAsync(Example);

        var waiting = await WaitingAsync(till, restarted: true);
        Assert.Equal([first, second], waiting.Select(t => t.JobId));
        Assert.Equal((Example.Destination, Example.Title, false), (waiting[1].Content.Destination, waiting[1].Content.Title, waiting[1].IsReprint));
        Assert.Equal(Example.Lines, waiting[1].Content.Lines);

        await till.SendAsync(new MarkJob(first, JobState.Printed));
        await till.SendAsync(new MarkJob(second, JobState.MayHavePrinted));
        Assert.Equal((second, true), (await WaitingAsync(till, restarted: true)).Select(t => (t.JobId, t.IsReprint)).Single());

        await till.SendAsync(new MarkJob(second, JobState.Printed));
        Assert.Empty(await WaitingAsync(till, restarted: false));
        Assert.Equal("job.state-impossible", await till.RefusalAsync(new MarkJob(second, JobState.Waiting)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_job_disappears_when_the_change_that_caused_it_fails(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Use(new JobThenFailureHandler());
        await Assert.ThrowsAsync<InvalidOperationException>(() => till.SendAsync(new JobThenFailure()));
        Assert.Empty(await WaitingAsync(till, restarted: false));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_jobs_are_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal("job.empty", await till.RefusalAsync(Example with { Lines = [] }));
        Assert.Equal("job.destination-missing", await till.RefusalAsync(Example with { Destination = "" }));
        Assert.Equal("job.unknown", await till.RefusalAsync(new MarkJob(Guid.NewGuid(), JobState.Printed)));
    }

    private static async Task<IReadOnlyList<Job>> WaitingAsync(Till till, bool restarted)
    {
        var database = restarted ? TestSite.On(till.Site.Raw).Database : till.Site.Database;
        await using var transaction = await database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        return await transaction.Jobs.ReadWaitingAsync(CancellationToken.None);
    }

    private sealed record JobThenFailure : ICommand<bool>;

    private sealed class JobThenFailureHandler : OpenCommandHandler<JobThenFailure, bool>
    {
        protected override async Task<bool> HandleAsync(
            JobThenFailure command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
        {
            await transaction.Jobs.SaveAsync(new Job(Guid.NewGuid(), Example, JobState.Waiting, DateTimeOffset.UnixEpoch, context.UserId), cancel);
            throw new InvalidOperationException("Failed on purpose.");
        }
    }
}
