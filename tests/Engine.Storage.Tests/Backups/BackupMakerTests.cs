using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Storage.Backups;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Modules.Restaurant;

namespace Engine.Storage.Tests.Backups;

public sealed class BackupMakerTests(PostgresServer server)
{
    private static readonly SystemSecretSource Secrets = new();
    private static readonly RecoveryKey Key = RecoveryKey.Create(Secrets);
    private static readonly DateTimeOffset Night = new(2026, 12, 29, 4, 0, 0, TimeSpan.FromHours(5));

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_backup_that_is_made_while_others_sell_holds_one_moment_and_gives_the_same_totals()
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.InstallAsync(new RestaurantModule());
        await using var till = await Till.OpenAsync(site, "restaurant");
        await MixedWork.DineAsync(till);
        await MixedWork.DoAsync(till);
        var closed = new DateOnly(2026, 12, 28);
        var before = await ReportsAsync(site, closed);
        var countBefore = await CountAsync(site);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var selling = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested) await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        }, Cancel);
        while (await CountAsync(site) == countBefore) await Task.Delay(5, Cancel);
        var backups = new List<(SiteBackup Backup, int AtLeast, int AtMost)>();
        for (var i = 0; i < 5; i++)
        {
            var atLeast = await CountAsync(site);
            var backup = await Maker(site).MakeAsync(Night.AddMinutes(i), Cancel);
            backups.Add((backup, atLeast, await CountAsync(site)));
        }

        await stop.CancelAsync();
        await selling;
        Assert.True(backups[^1].AtLeast > backups[0].AtLeast, "Nobody could sell while the backups were made.");
        foreach (var (backup, atLeast, atMost) in backups)
        {
            await using var restored = await RestoreAsync(site, backup);
            Assert.InRange(await CountAsync(restored), atLeast, atMost);
            Assert.Equal(before, await ReportsAsync(restored, closed));
            Assert.Equal(0, await restored.Raw.ReadAsync<int>(
                """
                SELECT COUNT(*) FROM documents d WHERE d.net_paisa + d.tax_paisa <> (SELECT SUM(amount_paisa) FROM document_payments p WHERE p.document_id = d.document_id)
                  OR NOT EXISTS (SELECT 1 FROM document_lines l WHERE l.document_id = d.document_id) OR NOT EXISTS (SELECT 1 FROM document_tax t WHERE t.document_id = d.document_id)
                """));
        }
    }

    [Fact]
    public async Task Many_on_one_day_do_not_push_out_the_nights_before()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var folder = Path.Combine(till.Site.Raw.Folder, "backups");
        for (var day = 0; day < 14; day++) await Maker(till.Site).MakeAsync(Night.AddDays(day), Cancel);
        for (var minute = 1; minute <= 5; minute++) await Maker(till.Site).MakeAsync(Night.AddDays(13).AddMinutes(minute), Cancel);
        Assert.Equal(
            [Night.AddDays(13).AddMinutes(5), .. Enumerable.Range(0, 13).Select(d => Night.AddDays(d)).Reverse()],
            new BackupFolder(folder).List().Select(b => b.MadeAt));
    }

    [Fact]
    public async Task The_last_fourteen_stay_and_files_of_others_are_never_touched()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var folder = Directory.CreateDirectory(Path.Combine(till.Site.Raw.Folder, "backups")).FullName;
        string[] others = ["holiday.jpg", "backup-of-my-photos.zip", "backup-20260101T000000Z.engine.zip"];
        foreach (var name in others) await File.WriteAllTextAsync(Path.Combine(folder, name), "x", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "backup-20260101T000000Z.engine.unfinished"), "x", Cancel);

        for (var day = 0; day < 17; day++) await Maker(till.Site).MakeAsync(Night.AddDays(day), Cancel);
        Assert.Equal(Enumerable.Range(3, 14).Select(d => Night.AddDays(d)).Reverse(), new BackupFolder(folder).List().Select(b => b.MadeAt));
        Assert.Equal(others.Order(), Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Where(n => !n.EndsWith("Z.engine", StringComparison.Ordinal)).Order());
        Assert.Empty(Directory.GetFiles(till.Site.Raw.Folder, "*.copy*"));
    }

    [Fact]
    public async Task A_new_backup_stays_even_if_the_clock_was_years_ahead_before()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        for (var day = 0; day < 14; day++) await Maker(till.Site).MakeAsync(Night.AddYears(5).AddDays(day), Cancel);
        var made = await Maker(till.Site).MakeAsync(Night, Cancel);
        var list = new BackupFolder(Path.GetDirectoryName(made.File)!).List();
        Assert.Equal(14, list.Count);
        Assert.Equal(made, list[^1]);
    }

    [Fact]
    public async Task A_damaged_database_never_pushes_out_the_good_backups()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        for (var i = 0; i < 60; i++) await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        for (var day = 0; day < 14; day++) await Maker(till.Site).MakeAsync(Night.AddDays(day), Cancel);
        var before = Files(till);

        await till.Site.Raw.DamageAsync();
        var problem = await Assert.ThrowsAsync<BackupException>(() => Maker(till.Site).MakeAsync(Night.AddDays(20), Cancel));
        Assert.Equal("backup.database-damaged", problem.Code);
        Assert.Equal(before, Files(till));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Without_enough_space_nothing_is_begun_and_the_others_stay(bool isWorkDiskFull)
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await Maker(till.Site).MakeAsync(Night, Cancel);
        var before = Files(till);
        var problem = await Assert.ThrowsAsync<BackupException>(() => Maker(
            till.Site, file => file.EndsWith(".copy", StringComparison.Ordinal) == isWorkDiskFull ? 1_000 : null).MakeAsync(Night.AddDays(1), Cancel));
        Assert.Equal("backup.disk-full", problem.Code);
        Assert.Equal(before, Files(till));
    }

    [Fact]
    public async Task A_place_that_cannot_be_written_to_gives_a_reason()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await File.WriteAllTextAsync(Path.Combine(till.Site.Raw.Folder, "backups"), "This is a file.", Cancel);
        Assert.Equal("backup.failed", (await Assert.ThrowsAsync<BackupException>(() => Maker(till.Site).MakeAsync(Night, Cancel))).Code);
    }

    internal static BackupMaker Maker(TestSite site, Func<string, long?>? readFreeSpace = null) => new(
        site.Raw.AppConnection, Path.Combine(site.Raw.Folder, "site.db.copy"), new BackupFolder(Path.Combine(site.Raw.Folder, "backups")), Key, Secrets,
        readFreeSpace ?? (_ => null));

    private static string[] Files(Till till) => [.. Directory.GetFiles(Path.Combine(till.Site.Raw.Folder, "backups")).Order()];

    private static Task<int> CountAsync(TestSite site) => site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents");

    /// <summary>Opens a backup as a database of its own, for the same people.</summary>
    private static async Task<TestSite> RestoreAsync(TestSite site, SiteBackup backup)
    {
        var raw = RawDatabase.CreateEmpty();
        await using (var file = File.OpenRead(backup.File))
        await using (var content = File.Create(Path.Combine(raw.Folder, "site.db"))) await BackupFile.ReadAsync(file, content, Key, Cancel);
        var restored = TestSite.On(raw);
        restored.ActAs(site);
        await restored.InstallAsync(new RestaurantModule());
        return restored;
    }

    private static async Task<List<string>> ReportsAsync(TestSite site, DateOnly day)
    {
        var rows = new List<string>();
        foreach (var report in MixedWork.Reports)
            rows.AddRange((await site.AskAsync(new RunReport(report, [site.Site], day, day))).Rows.Select(r => $"{report}: {string.Join('|', r)}"));
        Assert.True(rows.Count > MixedWork.Reports.Length);
        return rows;
    }
}
