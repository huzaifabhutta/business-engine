using Engine.Contracts.Health;
using Engine.Contracts.Security;
using Engine.Core.Health;
using Engine.Runtime.Recovery;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Health;

public sealed class ReadHealthTests(PostgresServer server)
{
    private static readonly ComputerCondition Full = new("1.0.0", 5, null, "backup.disk-full", 2);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Everyone_at_the_site_sees_a_warning_until_its_reason_is_gone()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var site = pair.Till.Site;
        site.Role = StaffRole.Operator;
        Assert.Equal([], (await site.AskAsync(new ReadHealth())).Warnings);

        await site.NoteComputerAsync(Full);
        site.Time.Now += TimeSpan.FromDays(3);
        var bad = await site.AskAsync(new ReadHealth());
        Assert.Equal([SiteWarnings.LowDiskSpace, SiteWarnings.NoBackup, SiteWarnings.NotSynced], bad.Warnings);
        Assert.Equal("backup.disk-full", bad.BackupProblem);

        await site.NoteComputerAsync(new ComputerCondition("1.0.0", 50_000_000_000, site.Time.Now, null, 0));
        Assert.Equal([SiteWarnings.NotSynced], (await site.AskAsync(new ReadHealth())).Warnings);
        await pair.SendAllAsync();
        var good = await site.AskAsync(new ReadHealth());
        Assert.Equal(([], null), (good.Warnings.ToArray(), good.BackupProblem));
    }

    [Fact]
    public async Task What_another_computer_saw_before_warns_nobody()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        await site.NoteComputerAsync(Full);
        site.MoveToNewComputer();
        Assert.Empty((await site.AskAsync(new ReadHealth())).Warnings);
    }

    [Fact]
    public async Task A_computer_that_just_took_over_an_old_site_is_not_blamed_for_a_missing_backup()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        site.Time.Now += TimeSpan.FromDays(300);
        site.MoveToNewComputer();
        await site.SendAsync(new ContinueSite(ContinueReason.Replaced, site.Time.Now));
        var computer = Full with { FreeBytes = null, BackupProblem = null };
        await site.NoteComputerAsync(computer);
        Assert.Empty((await site.AskAsync(new ReadHealth())).Warnings);
        site.Time.Now += TimeSpan.FromDays(3);
        Assert.Equal([SiteWarnings.NoBackup], (await site.AskAsync(new ReadHealth())).Warnings);
    }

    [Fact]
    public async Task Support_finds_the_newest_condition_in_the_cloud()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.Till.Site.NoteComputerAsync(Full);
        await pair.SendAllAsync();
        await pair.Till.Site.NoteComputerAsync(Full with { FreeBytes = 7, BackupProblem = null });
        Assert.True((await pair.Outbox.ReadNextAsync(Cancel))!.IsComplete);
        await pair.SendAllAsync();
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_health"));
        Assert.Equal(7, await pair.Cloud.ReadAsync<long>("SELECT free_bytes FROM site_health WHERE backup_problem IS NULL"));
        Assert.Empty(await pair.Inbox.CompareAsync(pair.Sender, (await pair.Outbox.ReadFiguresAsync(Cancel))!, Cancel));
    }
}
