using System.Text.Json;
using App.Site.Backups;
using App.Site.Health;
using App.Site.Tests.Taxes;
using Engine.Contracts.Customers;

namespace App.Site.Tests.Health;

public sealed class SupportReportTests
{
    [Fact]
    public async Task It_names_the_version_the_room_on_the_disk_and_the_faults_but_nobody_and_no_secret()
    {
        await using var node = await TestNode.OpenAsync(
            null, options => options with { ReadFreeSpace = _ => 5_000, BackupTimes = new BackupTimes { Pause = TimeSpan.FromMilliseconds(20) } });
        await node.Counter.SendAsync(new SaveContact(Guid.NewGuid(), "Bilal Ahmed", "0300 1234567"));
        await node.WaitForLogAsync("backup.disk-full");
        await TaxSendingTests.SellAsync(node);

        var report = await node.Counter.AskAsync(new ReadSupportReport());
        Assert.Equal((node.Site, ProgramVersion.Current, 5_000), (report.SiteId, report.Version, report.FreeBytes));
        Assert.True(report.DatabaseBytes > 10_000);
        Assert.Contains(report.Faults, f => f.Code.StartsWith("backup.disk-full", StringComparison.Ordinal) && f.Source == "App.Site.Backups.NightlyBackup");

        var text = JsonSerializer.Serialize(report);
        string[] hidden = ["Bilal", "1234567", "Ayesha", "Hamza", "Sample Business", "Tea", TestNode.OwnerPin.Reveal(), node.Counter.Key.Reveal(), node.Folder];
        Assert.All(hidden, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_operator_does_not_get_it()
    {
        await using var node = await TestNode.OpenAsync();
        using var tablet = await node.AddTabletAsync();
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new ReadSupportReport())).Code);
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new MakeBackup())).Code);
    }

    [Fact]
    public async Task Somebody_who_asks_for_a_backup_does_not_wait_for_the_night()
    {
        await using var node = await TestNode.OpenAsync(null, options => options with { BackupTimes = new BackupTimes { Pause = TimeSpan.FromHours(1) } });
        for (var wanted = 1; wanted <= 2; wanted++)
        {
            // Also when there is one of this night already.
            await node.Counter.SendAsync(new MakeBackup());
            for (var i = 0; node.Node.Backups!.List().Count < wanted && i < 400; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
            Assert.Equal(wanted, node.Node.Backups!.List().Count);
            await Task.Delay(1_100, TestContext.Current.CancellationToken);
        }
    }
}
