using App.Site.Recovery;
using App.Site.Tests.Recovery;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Storage.Backups;
using Engine.Storage.Tests;

namespace App.Site.Tests.Live;

/// <summary>What was only tried out never counts as real, in whatever way somebody tries to bring the two together.</summary>
public sealed class ApartTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_site_begins_with_testing_and_changes_only_by_going_live()
    {
        await using var node = await TestNode.StartAsync();
        var counter = node.AddScreen();
        counter.User = node.Staff[StaffRole.Owner];
        var setUp = new SetUpSite(node.CreateSettings(), TestNode.OwnerPin, "Counter", counter.Key, "1");
        Assert.Equal("settings.mode-fixed", (await counter.RefusalAsync(setUp with { Settings = setUp.Settings with { Mode = OperatingMode.Live } })).Code);
        await counter.SendAsync(setUp);
        await counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.Equal("settings.mode-fixed", (await counter.RefusalAsync(new ApplySettings(setUp.Settings with { Mode = OperatingMode.Live }))).Code);
    }

    [Fact]
    public async Task A_number_that_was_used_for_testing_is_refused_for_real_sales_also_long_after_going_live()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await GoingLiveTests.OpenAsync(service);
        await TaxSendingTests.WaitAsync(node, (await GoingLiveTests.SellAsync(node)).SaleId, TaxStatus.Issued);
        await GoingLiveTests.CloseAsync(node);
        await GoLiveAsync(node);

        SaveTaxConnection With(string number) => new(new Dictionary<string, string> { ["1"] = number }, Sample.Submission.Classifications);
        Assert.Equal("settings.tax-registration-used", (await node.Counter.RefusalAsync(With("100001"))).Code);
        await node.Counter.SendAsync(With("700009"));
        Assert.Equal("settings.tax-registration-used", (await node.Counter.RefusalAsync(With("100001"))).Code);
    }

    [Fact]
    public async Task Every_report_of_a_live_site_begins_empty_and_then_has_only_real_sales()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await GoingLiveTests.OpenAsync(service);
        await GoingLiveTests.SellAsync(node);
        await GoingLiveTests.SellAsync(node);
        await GoingLiveTests.CloseAsync(node, 232);
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        Assert.Contains((await ReadAllAsync(node, today)).Values, r => r.Contains("\"232", StringComparison.Ordinal) || r.Contains("232", StringComparison.Ordinal));

        await using var unused = await GoingLiveTests.OpenAsync(service);
        var never = await ReadAllAsync(unused, today);
        await GoLiveAsync(node);
        Assert.NotEmpty(never);
        Assert.Equal(never, await ReadAllAsync(node, today));

        await GoingLiveTests.SellAsync(node);
        await GoingLiveTests.SellAsync(unused);
        Assert.Equal((await ReadAllAsync(unused, today))["SalesSummary"], (await ReadAllAsync(node, today))["SalesSummary"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_backup_of_test_sales_never_takes_the_place_of_real_records(bool isTestFolderThere)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await GoingLiveTests.OpenAsync(service);
        await GoingLiveTests.SellAsync(node);
        await GoingLiveTests.CloseAsync(node);
        var tested = Path.Combine(node.Folder, "kept.backup");
        File.Copy(await SiteRestoreTests.BackUpAsync(node), tested);
        await GoLiveAsync(node);
        await GoingLiveTests.SellAsync(node);
        var real = await SiteRestoreTests.BackUpAsync(node);

        await node.RestartAsync(async () =>
        {
            // As on a computer that took the place of the first one.
            if (!isTestFolderThere) Directory.Move(Path.Combine(node.Folder, "test"), Path.Combine(node.Folder, "elsewhere"));
            Assert.Equal("backup.of-testing", (await Assert.ThrowsAsync<BackupException>(() => RestoreAsync(node, tested))).Code);
            await RestoreAsync(node, real);
        });
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 0"));
    }

    private static Task<RestoredSite> RestoreAsync(TestNode node, string file) =>
        SiteRestore.RunAsync(node.Options(), file, () => throw new InvalidOperationException("The key was there."), Cancel);

    private static async Task GoLiveAsync(TestNode node)
    {
        await GoingLiveTests.GoLiveAsync(node);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
    }

    /// <summary>Every report over a year, as text. The IDs of two sites differ, so they are taken out.</summary>
    private static async Task<Dictionary<string, string>> ReadAllAsync(TestNode node, DateOnly today)
    {
        var all = new Dictionary<string, string>();
        foreach (var report in await node.Counter.AskAsync(new ListReports()))
        {
            var table = await node.Counter.AskAsync(new RunReport(report.Name, [node.Site], today.AddDays(-365), today));
            all[report.Name] = System.Text.Json.JsonSerializer.Serialize(table.Rows).Replace($"{node.Site}", "site", StringComparison.OrdinalIgnoreCase);
        }

        return all;
    }
}
