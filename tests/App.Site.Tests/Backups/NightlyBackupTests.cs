using System.Text;
using App.Site.Backups;
using Engine.Storage.Backups;

namespace App.Site.Tests.Backups;

public sealed class NightlyBackupTests
{
    private static readonly TimeZoneInfo Karachi = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("28 04:00", "28 23:59", false)]
    [InlineData("28 04:00", "29 03:59", false)]
    [InlineData("28 04:00", "29 04:00", true)]
    [InlineData("28 23:00", "29 04:00", true)]
    [InlineData("29 03:59", "29 04:00", true)]
    [InlineData("29 04:01", "29 12:00", false)]
    [InlineData("25 04:00", "29 11:30", true)]
    [InlineData("30 04:00", "29 11:30", true)]
    public void One_is_due_after_each_night_also_if_the_computer_was_off(string last, string now, bool isDue) =>
        Assert.Equal(isDue, NightlyBackup.IsDue([new SiteBackup("x", At(last))], At(now), Karachi));

    [Fact]
    public void The_first_one_does_not_wait_for_the_night() => Assert.True(NightlyBackup.IsDue([], At("28 12:00"), Karachi));

    [Fact]
    public async Task The_site_program_makes_one_by_itself_in_the_chosen_folder_that_only_its_key_opens()
    {
        var elsewhere = Directory.CreateTempSubdirectory("engine-backups");
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { BackupFolder = elsewhere.FullName, BackupTimes = new BackupTimes { Pause = TimeSpan.FromMilliseconds(20) } };
        await node.RestartAsync();
        var folder = new BackupFolder(elsewhere.FullName);
        for (var i = 0; folder.List().Count == 0 && i < 500; i++) await Task.Delay(20, Cancel);
        var backup = Assert.Single(folder.List());
        await Task.Delay(200, Cancel);
        await node.Node.DisposeAsync();
        Assert.Equal(backup, Assert.Single(folder.List()));

        var keyFile = Path.Combine(node.Folder, "recovery-key");
        var key = RecoveryKey.Read(await File.ReadAllTextAsync(keyFile, Cancel))!;
        using var content = new MemoryStream();
        await using (var file = File.OpenRead(backup.File)) await BackupFile.ReadAsync(file, content, key, Cancel);
        Assert.StartsWith("SQLite format 3", Encoding.ASCII.GetString(content.ToArray(), 0, 20), StringComparison.Ordinal);
        Assert.DoesNotContain(key.Text.Reveal(), node.ReadLogs(), StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(keyFile));
        Assert.Empty(Directory.GetFiles(node.Folder, "*.copy*"));
        elsewhere.Delete(recursive: true);
    }

    [Fact]
    public async Task Selling_goes_on_when_the_backup_fails()
    {
        await using var node = await TestNode.OpenAsync();
        node.Change = options => options with { ReadFreeSpace = _ => 5, BackupTimes = new BackupTimes { Pause = TimeSpan.FromMilliseconds(20) } };
        await node.RestartAsync();
        for (var i = 0; !node.ReadLogs().Contains("backup.disk-full", StringComparison.Ordinal) && i < 500; i++) await Task.Delay(20, Cancel);
        Assert.Contains("backup.disk-full", node.ReadLogs(), StringComparison.Ordinal);
        Assert.Single(await node.Counter.AskAsync(new Engine.Contracts.Items.FindItems("tea")));
    }

    [Fact]
    public void The_place_of_the_backups_can_be_chosen() => Assert.Equal("/other", SiteNodeOptions.Read(["--backups", "/other"])!.BackupFolder);

    [Fact]
    public void The_free_space_of_this_disk_is_known() =>
        Assert.InRange(DiskSpace.ReadFree(Path.Combine(Path.GetTempPath(), "site.db"))!.Value, 1, long.MaxValue);

    private static DateTimeOffset At(string time) =>
        DateTimeOffset.ParseExact($"2026-12-{time} +05:00", "yyyy-MM-dd HH:mm zzz", System.Globalization.CultureInfo.InvariantCulture);
}
