using System.Diagnostics;
using System.IO.Compression;
using App.Site.Backups;
using App.Site.Updates;
using App.Updates.Exchange;
using App.Updates.Packages;
using App.Updates.Programs;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;
using Engine.Storage.Backups;

namespace App.Site.Tests.Updates;

/// <summary>A downloaded update waits for a quiet time. At the end, the launcher would take over.</summary>
public sealed class UpdateWatchTests
{
    private static readonly TimeZoneInfo Karachi = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    private readonly ManualTime _time = new(DateTimeOffset.UtcNow);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task It_waits_until_the_night_and_makes_a_backup_first()
    {
        await using var node = await OpenAsync();
        await StaysAsync(node);
        _time.Now = Night(4);
        await StaysAsync(node, "There is nothing to install.");

        // Yesterday's backup does not know what was sold today.
        var old = Path.Combine(node.Folder, "backups", $"backup-{DateTimeOffset.UtcNow.AddHours(-20):yyyyMMdd'T'HHmmss'Z'}.engine");
        Directory.CreateDirectory(Path.GetDirectoryName(old)!);
        await File.WriteAllTextAsync(old, "yesterday", Cancel);
        Offer(node);
        await node.Node.UpdateReady!.WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        Assert.Equal((2, _time.Now), (Backups(node).Count, Backups(node)[0].MadeAt));
    }

    [Fact]
    public async Task An_open_order_is_never_interrupted()
    {
        await using var node = await OpenAsync();
        var order = await node.SendInsideAsync(new PlaceOrder(ApiAnswerTests.Order(node)));
        Offer(node);
        _time.Now = Night(4);
        await StaysAsync(node);
        await node.SendInsideAsync(new ChangeFulfilment(order, FulfilmentStatus.Cancelled, null, "Nobody came"));
        await StaysAsync(node, "Somebody was here a moment ago.");
        _time.Now = Night(4).AddMinutes(40);
        await node.Node.UpdateReady!.WaitAsync(TimeSpan.FromSeconds(10), Cancel);
    }

    [Fact]
    public async Task Without_a_backup_nothing_is_installed()
    {
        await using var node = await OpenAsync(o => o with { BackupFolder = Path.Combine(o.DataFolder, "node-id") });
        Offer(node);
        _time.Now = Night(4);
        await node.WaitForLogAsync("backup.failed");
        await StaysAsync(node);
    }

    [Fact]
    public async Task Without_enough_room_on_the_disk_nothing_is_interrupted()
    {
        await using var node = await OpenAsync(o => o with { ReadFreeSpace = _ => 1_000 });
        Offer(node);
        _time.Now = Night(4);
        await node.WaitForLogAsync("not enough free space for an update");
        await StaysAsync(node);
        Assert.Empty(Backups(node));
    }

    [Fact]
    public async Task Whoever_begins_to_work_during_the_backup_is_not_interrupted()
    {
        TestNode? open = null;
        var looks = 0;
        await using var node = await OpenAsync(o => o with
        {
            ReadFreeSpace = _ =>
            {
                // The second look is part of the backup.
                if (Interlocked.Increment(ref looks) == 2) open!.SendInsideAsync(new PlaceOrder(ApiAnswerTests.Order(open))).GetAwaiter().GetResult();
                return long.MaxValue / 2;
            },
        });
        open = node;
        Offer(node);
        _time.Now = Night(4);

        // On a busy computer the backup itself takes a while.
        for (var i = 0; i < 200 && Backups(node).Count == 0; i++) await Task.Delay(50, Cancel);
        await StaysAsync(node);
        Assert.Single(Backups(node));

        // Nobody stays signed in until the next night, so the clock goes back before somebody at the counter looks.
        _time.Now = DateTimeOffset.UtcNow;
        Assert.Single(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task What_is_no_update_is_removed()
    {
        await using var node = await OpenAsync();
        Offer(node, "<html>Sign in to this Wi-Fi</html>");
        _time.Now = Night(4);
        await StaysAsync(node);
        Assert.Null(new UpdateFolder(node.Folder).Find());
    }

    [Fact]
    public async Task Without_the_launcher_nobody_waits_for_updates()
    {
        await using var node = await TestNode.OpenAsync();
        Assert.Null(node.Node.UpdateReady);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public async Task Just_after_the_start_of_the_computer_the_real_program_ends_for_the_launcher()
    {
        // Everybody went home two hours ago.
        _time.Now = DateTimeOffset.UtcNow.AddHours(-2);
        await using var node = await TestNode.StartAsync();
        node.Change = o => o with { Time = _time };
        await node.RestartAsync();
        using (var counter = new Screen(node.Node.Address, node.Business, node.Site) { User = node.Staff[StaffRole.Owner] })
            await counter.SendAsync(new SetUpSite(node.CreateSettings(), TestNode.OwnerPin, "Counter", counter.Key, "1"));
        await node.Node.DisposeAsync();
        Offer(node);
        using var program = Process.Start(new ProcessStartInfo(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "App.Site", "debug", OperatingSystem.IsWindows() ? "App.Site.exe" : "App.Site"),
            [SiteSupervisor.UntilInputEnds, "--data", node.Folder, "--address", "http://127.0.0.1:0"])
        { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, Environment = { ["DOTNET_ROOT"] = Path.GetDirectoryName(Path.GetFullPath(DotnetProgram.Path)) } })!;
        try
        {
            using var late = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            late.CancelAfter(TimeSpan.FromSeconds(20));
            await program.WaitForExitAsync(late.Token);
        }
        finally
        {
            if (!program.HasExited) program.Kill();
        }

        Assert.Equal(SiteExit.InstallUpdate, program.ExitCode);
        Assert.Single(Backups(node));
    }

    /// <summary>A site under the launcher, whose clock stands in the hand of the test.</summary>
    private async Task<TestNode> OpenAsync(Func<SiteNodeOptions, SiteNodeOptions>? change = null)
    {
        var node = await TestNode.OpenAsync();
        node.Change = o => (change ?? (x => x))(o with { EndsWithInput = true, Time = _time, UpdateTimes = new UpdateTimes { Pause = TimeSpan.FromMilliseconds(20) }, BackupTimes = new BackupTimes { Pause = TimeSpan.FromHours(1) } });
        await node.RestartAsync();
        return node;
    }

    private static async Task StaysAsync(TestNode node, string? why = null)
    {
        await Task.WhenAny(node.Node.UpdateReady!, Task.Delay(300, Cancel));
        Assert.False(node.Node.UpdateReady!.IsCompleted, why);
    }

    private static void Offer(TestNode node, string? text = null)
    {
        var folder = Directory.CreateDirectory(new UpdateFolder(node.Folder).Path).FullName;
        using (var zip = ZipFile.Open(Path.Combine(folder, "new.zip"), ZipArchiveMode.Create)) zip.CreateEntry("BusinessEngine");

        // In one step, as the download does. The site looks all the time, and would remove one that is only half there.
        SafeFile.Write(Path.Combine(folder, "new.json"), text ?? new SignedPackage("{}", "unknown").Write());
    }

    private static IReadOnlyList<SiteBackup> Backups(TestNode node) => new BackupFolder(Path.Combine(node.Folder, "backups")).List();

    /// <summary>An hour of the next night in Karachi.</summary>
    private static DateTimeOffset Night(int hour)
    {
        var tomorrow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Karachi).Date.AddDays(1).AddHours(hour);
        return new DateTimeOffset(tomorrow, TimeSpan.FromHours(5));
    }
}
