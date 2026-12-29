using App.Site.Health;
using App.Site.Logs;
using Engine.Contracts.Health;
using Engine.Core.Health;

namespace App.Site.Tests.Health;

public sealed class HealthWatchTests
{
    private static readonly ComputerCondition Fine = new("1.0.0", SiteCondition.LowDiskSpace, null, null, 0);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_full_disk_shows_up_soon_and_goes_away_by_itself()
    {
        var free = 5L;
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { ReadFreeSpace = _ => Interlocked.Read(ref free), HealthTimes = new HealthTimes { Pause = TimeSpan.FromMilliseconds(20) } };
        await node.RestartAsync();
        using var tablet = await node.AddTabletAsync();
        await WaitAsync(tablet, SiteWarnings.LowDiskSpace);
        Interlocked.Exchange(ref free, 50_000_000_000);
        await WaitAsync(tablet);
    }

    [Fact]
    public async Task What_the_program_sees_is_written_only_when_it_is_news_or_an_hour_has_passed()
    {
        var free = 50_000_000_000;
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { ReadFreeSpace = _ => Interlocked.Decrement(ref free), HealthTimes = new HealthTimes { Pause = TimeSpan.FromMilliseconds(5) } };
        await node.RestartAsync();
        await Task.Delay(400, Cancel);
        var first = await node.ReadTextAsync("SELECT noted_at || ' ' || free_bytes FROM site_health");
        await Task.Delay(200, Cancel);
        Assert.Equal(first, await node.ReadTextAsync("SELECT noted_at || ' ' || free_bytes FROM site_health"));

        node.Change = options => options with { HealthTimes = new HealthTimes { Pause = TimeSpan.FromMilliseconds(5), Longest = TimeSpan.FromMilliseconds(50) } };
        await node.RestartAsync();
        await Task.Delay(400, Cancel);
        var second = await node.ReadTextAsync("SELECT noted_at || ' ' || free_bytes FROM site_health");
        await Task.Delay(300, Cancel);
        Assert.NotEqual(second, await node.ReadTextAsync("SELECT noted_at || ' ' || free_bytes FROM site_health"));
    }

    [Fact]
    public void Only_what_someone_wants_to_know_at_once_is_news()
    {
        Assert.False(HealthWatch.IsNews(Fine, Fine with { FreeBytes = Fine.FreeBytes + 9 }));
        Assert.True(HealthWatch.IsNews(Fine, Fine with { FreeBytes = Fine.FreeBytes - 1 }));
        Assert.True(HealthWatch.IsNews(Fine, Fine with { BackupProblem = "backup.failed" }));
        Assert.True(HealthWatch.IsNews(Fine, Fine with { LastBackupAt = DateTimeOffset.UnixEpoch }));
        Assert.True(HealthWatch.IsNews(Fine, Fine with { ErrorCount = 1 }));
    }

    [Fact]
    public void The_version_says_from_which_commit_the_program_was_made() => Assert.Matches(@"^\d+\.\d+\.\d+(\+[0-9a-f]{7})?$", HealthWatch.ProgramVersion);

    [Fact]
    public void Errors_count_for_a_day()
    {
        var time = new MovedTime();
        var errors = new ErrorCounter(time);
        errors.Add();
        time.Now += TimeSpan.FromHours(23);
        for (var i = 0; i < 2_000; i++) errors.Add();
        Assert.Equal(1_000, errors.CountLastDay());
        time.Now += TimeSpan.FromHours(24);
        Assert.Equal(0, errors.CountLastDay());
    }

    [Fact]
    public async Task An_error_of_the_program_is_counted_for_support()
    {
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with
        {
            ReadFreeSpace = _ => 5,
            HealthTimes = new HealthTimes { Pause = TimeSpan.FromMilliseconds(20) },
            BackupTimes = new Site.Backups.BackupTimes { Pause = TimeSpan.FromMilliseconds(20) },
        };
        await node.RestartAsync();
        for (var i = 0; await node.ReadTextAsync("SELECT error_count || ' ' || backup_problem FROM site_health") is not "1 backup.disk-full"; i++)
        {
            Assert.True(i < 300, "The error was not counted.");
            await Task.Delay(20, Cancel);
        }
    }

    private static async Task WaitAsync(Screen screen, params string[] warnings)
    {
        for (var i = 0; !(await screen.AskAsync(new ReadHealth())).Warnings.SequenceEqual(warnings); i++)
        {
            Assert.True(i < 300, "The warnings did not change.");
            await Task.Delay(20, Cancel);
        }
    }

    private sealed class MovedTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
