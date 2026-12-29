using System.Diagnostics;
using App.Site.Recovery;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Tests;
using Microsoft.Data.Sqlite;

namespace App.Site.Tests.Recovery;

public sealed class SiteRestoreTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_same_old_backup_restored_twice_never_leads_to_a_number_that_was_used_before()
    {
        await using var node = await TestNode.OpenAsync();
        List<string> invoices = [await SellAsync(node), await SellAsync(node)];
        var backup = await BackUpAsync(node);
        invoices.Add(await SellAsync(node));
        var folders = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            await node.RestartAsync(async () =>
            {
                var restored = await RunAsync(node, backup);
                Assert.Equal((0, false), (restored.DoubtfulInvoices, restored.IsSendingToCloud));
                Assert.InRange(restored.RecordsUntil, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
                folders.Add(restored.OldFiles!);
            });

            // The counter and everyone's PIN are as they were, so work goes on at once.
            Assert.Equal(invoices[..2].Order(), (await node.Counter.AskAsync(new ListSales(await DayAsync(node)))).Select(s => s.InvoiceNumber).Order());
            invoices.AddRange([await SellAsync(node), await SellAsync(node)]);
        }

        await node.Node.DisposeAsync();
        Assert.Equal(7, invoices.Distinct().Count());
        Assert.Equal(2, folders.Distinct().Count());
        var events = (await Task.WhenAll(folders.Append(node.Folder).Select(EventsAsync))).SelectMany(e => e).ToLookup(e => (e.Node, e.Sequence), e => e.Id);
        Assert.True(events.Count >= 9, $"{events.Count} events");
        Assert.All(events, e => Assert.Single(e.Distinct()));
        Assert.Equal(3, events.Select(e => e.Key.Node).Distinct().Count());
    }

    [Fact]
    public async Task On_another_computer_the_key_from_paper_opens_the_backup_and_is_kept_for_the_next_ones()
    {
        await using var node = await TestNode.OpenAsync();
        await SellAsync(node);
        var backup = await BackUpAsync(node);
        var paper = await File.ReadAllTextAsync(Path.Combine(node.Folder, "recovery-key"), Cancel);
        var other = Directory.CreateTempSubdirectory("engine-restore");
        var options = node.Options() with { DataFolder = other.FullName };

        foreach (var wrong in new[] { null, "no key", RecoveryKey.Create(new SystemSecretSource()).Text.Reveal() })
            Assert.Equal("backup.wrong-key", (await Assert.ThrowsAsync<BackupException>(() => SiteRestore.RunAsync(options, backup, () => wrong, Cancel))).Code);
        Assert.Equal(["in-use"], Directory.GetFiles(other.FullName).Select(Path.GetFileName));

        var restored = await SiteRestore.RunAsync(options, backup, () => paper.ToLowerInvariant(), Cancel);
        Assert.Null(restored.OldFiles);
        Assert.Equal(paper, await File.ReadAllTextAsync(Path.Combine(other.FullName, "recovery-key"), Cancel));
        await using (var second = await SiteNode.StartAsync(options, Cancel)) Assert.NotEqual(node.Node.Address, second.Address);
        other.Delete(recursive: true);
    }

    [Fact]
    public async Task A_backup_that_is_no_good_leaves_everything_as_it_was()
    {
        await using var node = await TestNode.OpenAsync();
        var invoice = await SellAsync(node);
        var good = await File.ReadAllBytesAsync(await BackUpAsync(node), Cancel);
        var cut = await WriteAsync(node, "cut", good[..^30]);
        var newer = await WriteAsync(node, "newer", await SealAsync(node, "INSERT INTO structure_steps VALUES ('engine', 9999, 'x', 'x')"));
        var empty = await WriteAsync(node, "empty", await SealAsync(node, "DROP TRIGGER site_settings_refuse_delete; DELETE FROM site_settings"));
        var damaged = await WriteAsync(node, "damaged", await SealAsync(node, null));

        await Assert.ThrowsAsync<IOException>(() => RunAsync(node, cut));
        await node.RestartAsync(async () =>
        {
            var before = Files(node);
            foreach (var (file, code) in new[] { (cut, "incomplete"), (newer, "not-usable"), (empty, "no-site"), (damaged, "database-damaged") })
                Assert.Equal($"backup.{code}", (await Assert.ThrowsAsync<BackupException>(() => RunAsync(node, file))).Code);
            await Assert.ThrowsAsync<FileNotFoundException>(() => RunAsync(node, Path.Combine(node.Folder, "nothing")));
            Assert.Equal(before, Files(node));
        });
        Assert.Equal(invoice, Assert.Single(await node.Counter.AskAsync(new ListSales(await DayAsync(node)))).InvoiceNumber);
    }

    [Theory]
    [InlineData("node-id")]
    [InlineData("node-id", "site.db")]
    public async Task After_a_power_cut_in_the_middle_the_program_does_not_start_and_the_same_can_be_done_again(params string[] moved)
    {
        await using var node = await TestNode.OpenAsync();
        var invoice = await SellAsync(node);
        var backup = await BackUpAsync(node);
        await node.RestartAsync(async () =>
        {
            await File.WriteAllTextAsync(Path.Combine(node.Folder, "being-replaced"), string.Empty, Cancel);
            var aside = Directory.CreateDirectory(Path.Combine(node.Folder, "before-20261229T030035Z")).FullName;
            foreach (var file in moved) File.Move(Path.Combine(node.Folder, file), Path.Combine(aside, file));
            await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(node.Options(), Cancel));
            await RunAsync(node, backup);
        });
        Assert.Equal(invoice, Assert.Single(await node.Counter.AskAsync(new ListSales(await DayAsync(node)))).InvoiceNumber);
    }

    [Fact]
    public async Task The_program_restores_a_backup_and_says_what_is_missing()
    {
        await using var node = await TestNode.OpenAsync();
        await SellAsync(node);
        var backup = await BackUpAsync(node);
        await node.Node.DisposeAsync();
        File.Delete(Path.Combine(node.Folder, "recovery-key"));
        using var program = Process.Start(new ProcessStartInfo(
            DotnetProgram.Path, [Path.Combine(AppContext.BaseDirectory, "App.Site.dll"), "--restore", backup, "--data", node.Folder])
        { RedirectStandardOutput = true, RedirectStandardInput = true, RedirectStandardError = true })!;
        await program.StandardInput.WriteLineAsync(Key.Text.Reveal());
        var said = await program.StandardOutput.ReadToEndAsync(Cancel);
        await program.WaitForExitAsync(Cancel);
        Assert.Equal((0, string.Empty), (program.ExitCode, await program.StandardError.ReadToEndAsync(Cancel)));
        Assert.StartsWith("Recovery key: The backup was restored. It holds everything until", said, StringComparison.Ordinal);
        Assert.Contains($"{node.Folder}{Path.DirectorySeparatorChar}before-", said, StringComparison.Ordinal);
        Assert.DoesNotContain(Key.Text.Reveal(), said, StringComparison.Ordinal);
    }

    [Fact]
    public void The_person_hears_about_doubtful_invoices_and_the_cloud()
    {
        var said = RecoveryWords.Describe(new RestoredSite(DateTimeOffset.UtcNow, 3, true, null));
        Assert.Contains("3 invoices may have been sent", said, StringComparison.Ordinal);
        Assert.Contains("The cloud does not accept this computer until support has looked at it", said, StringComparison.Ordinal);
        Assert.DoesNotContain("before are in", said, StringComparison.Ordinal);
    }

    private static readonly RecoveryKey Key = RecoveryKey.Create(new SystemSecretSource());

    internal static async Task<string> SellAsync(TestNode node) => (await node.Counter.SendAsync(ApiAnswerTests.Sell(node, 1))).InvoiceNumber;

    private static async Task<DateOnly> DayAsync(TestNode node) => (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;

    /// <summary>Makes a backup now, as the program does at night.</summary>
    internal static async Task<string> BackUpAsync(TestNode node)
    {
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "recovery-key"), Key.Text.Reveal(), Cancel);
        var maker = new BackupMaker(
            $"Data Source={Path.Combine(node.Folder, "site.db")}", Path.Combine(node.Folder, "test.copy"), new BackupFolder(Path.Combine(node.Folder, "backups")),
            Key, new SystemSecretSource(), _ => null);
        return (await maker.MakeAsync(DateTimeOffset.UtcNow, Cancel)).File;
    }

    private static Task<RestoredSite> RunAsync(TestNode node, string file) =>
        SiteRestore.RunAsync(node.Options(), file, () => throw new InvalidOperationException("The key was there."), Cancel);

    /// <summary>A backup of the same records with something changed, or with a damaged page.</summary>
    private static async Task<byte[]> SealAsync(TestNode node, string? change)
    {
        var copy = Path.Combine(node.Folder, "changed.copy");
        await using (var source = new SqliteConnection($"Data Source={Path.Combine(node.Folder, "site.db")};Pooling=False"))
        await using (var target = new SqliteConnection($"Data Source={copy};Pooling=False"))
        {
            await source.OpenAsync(Cancel);
            await target.OpenAsync(Cancel);
            source.BackupDatabase(target);
            await using var command = new SqliteCommand($"PRAGMA journal_mode = DELETE; {change}", target);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        if (change is null) await DamagedFile.MakeAsync(copy);
        using var file = new MemoryStream();
        await using (var content = File.OpenRead(copy)) await BackupFile.WriteAsync(content, file, Key, new SystemSecretSource(), Cancel);
        File.Delete(copy);
        return file.ToArray();
    }

    private static async Task<string> WriteAsync(TestNode node, string name, byte[] content)
    {
        var file = Path.Combine(node.Folder, "backups", name);
        await File.WriteAllBytesAsync(file, content, Cancel);
        return file;
    }

    private static string[] Files(TestNode node) =>
        [.. Directory.GetFileSystemEntries(node.Folder).Where(f => !f.EndsWith("in-use", StringComparison.Ordinal)).Select(f => $"{f} {File.GetLastWriteTimeUtc(f):O}").Order()];

    private static async Task<List<(string Node, long Sequence, string Id)>> EventsAsync(string folder)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(folder, "site.db")};Pooling=False");
        await connection.OpenAsync();
        await using var command = new SqliteCommand("SELECT node_id, sequence, event_id FROM events", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var events = new List<(string, long, string)>();
        while (await reader.ReadAsync()) events.Add((reader.GetString(0), reader.GetInt64(1), reader.GetString(2)));
        return events;
    }
}
