using System.Text.Json;
using Engine.Contracts.Sales;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;
using Modules.Restaurant;
using Modules.Restaurant.Menu;

namespace Engine.Storage.Tests.Sync;

public sealed class SiteOutboxTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_table_is_sent_or_has_a_written_reason_to_stay()
    {
        await using var till = await OpenAsync();
        var database = (SqliteDatabase)till.Site.Database;
        var all = (await till.Site.Raw.ReadAsync<string>("SELECT group_concat(name) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'")).Split(',');
        Assert.Equal(all.Order(), database.SyncedTables.Concat(SyncedTables.OnlyHere.Keys).Order());
        Assert.Contains("restaurant_sizes", database.SyncedTables);
        Assert.Contains("clothing_variants", (await OpenClothingAsync()).SyncedTables);
    }

    [Fact]
    public async Task Nothing_is_kept_for_a_site_without_a_cloud()
    {
        await using var till = await OpenAsync();
        await SellAsync(till);
        Assert.Equal(0, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM outbox"));
        Assert.Null(await Outbox(till).ReadNextAsync(Cancel));
    }

    [Fact]
    public async Task Everything_a_sale_changed_waits_in_one_piece()
    {
        await using var till = await OpenAsync();
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        var last = await ConfirmAllAsync(outbox);
        Assert.Null(await outbox.ReadNextAsync(Cancel));

        var sale = await SellAsync(till);
        var batch = (await outbox.ReadNextAsync(Cancel))!;
        Assert.Equal((last + 1, true, false), (batch.First, batch.IsComplete, batch.StartsCopy));
        Assert.Equal(
            ["audit_ends", "audit_entries", "cash_entries", "document_lines", "document_payments", "documents", "events", "exception_entries", "site_nodes", "stock_entries"],
            batch.Entries.Select(e => e.Table).Where(t => t != "document_tax").Distinct().Order());
        Assert.Equal(sale, Read(batch, "documents").Single().GetProperty("document_id").GetGuid());
        Assert.Equal(2, Read(batch, "document_lines").Count);
        Assert.Contains($"{sale}", Read(batch, "events")[^1].GetProperty("payload_json").GetString(), StringComparison.OrdinalIgnoreCase);

        // Reading again gives the same until the cloud confirms it.
        Assert.Equal(batch.Entries, (await outbox.ReadNextAsync(Cancel))!.Entries);
        await outbox.ConfirmAsync(batch.Last, Cancel);
        Assert.Null(await outbox.ReadNextAsync(Cancel));
        await SellAsync(till);
        var next = (await outbox.ReadNextAsync(Cancel))!;
        Assert.Equal((batch.Last + 1, batch.Entries[^1].CalculateFingerprint(batch.Last)), (next.First, next.PreviousFingerprint));
    }

    [Fact]
    public async Task Changes_in_the_tables_of_a_module_wait_too_also_when_a_row_is_removed()
    {
        await using var till = await OpenAsync();
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        await ConfirmAllAsync(outbox);

        var group = await till.SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), "کڑاہی", 1, true)));
        var extra = new Extra(Guid.NewGuid(), "Butter", 125, true, [group]);
        await till.SendAsync(new SaveExtra(extra));
        await till.SendAsync(new SaveExtra(extra with { GroupIds = [] }));
        var batch = (await outbox.ReadNextAsync(Cancel))!;
        Assert.Equal("کڑاہی", Read(batch, "restaurant_menu_groups").Single().GetProperty("name").GetString());
        Assert.Equal([false, true], batch.Entries.Where(e => e.Table == "restaurant_extra_groups").Select(e => e.IsRemoved));
    }

    [Fact]
    public async Task Nothing_waits_after_a_refusal()
    {
        await using var till = await OpenAsync();
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        await ConfirmAllAsync(outbox);
        Assert.NotEmpty(await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 1)))));
        Assert.Null(await outbox.ReadNextAsync(Cancel));
    }

    [Fact]
    public async Task A_complete_copy_holds_every_row_that_existed_before_and_no_secret()
    {
        await using var till = await OpenAsync();
        for (var i = 0; i < 3; i++) await SellAsync(till);
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);

        var first = (await outbox.ReadNextAsync(Cancel))!;
        Assert.Equal((1, true, string.Empty), (first.First, first.StartsCopy, first.PreviousFingerprint));
        var entries = await ReadAllAsync(outbox);
        foreach (var table in ((SqliteDatabase)till.Site.Database).SyncedTables)
            Assert.Equal((table, await till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM {table}")), (table, entries.Count(e => e.Table == table)));
        Assert.DoesNotContain(entries, e => e.RowJson.Contains("pin_hash", StringComparison.Ordinal) || e.RowJson.Contains("code_hash", StringComparison.Ordinal));

        // Starting again never uses a number twice.
        var last = (await till.Site.Raw.ReadAsync<long>("SELECT confirmed_number FROM sync_state"));
        await outbox.StartCopyAsync(Cancel);
        Assert.Equal((last + 1, true), ((await outbox.ReadNextAsync(Cancel))!.First, (await outbox.ReadNextAsync(Cancel))!.StartsCopy));
    }

    [Fact]
    public async Task A_batch_ends_between_two_commands_and_keeps_its_limits()
    {
        await using var till = await OpenAsync();
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        await ConfirmAllAsync(outbox);
        for (var i = 0; i < 260; i++) await SellAsync(till);
        var (batches, sales) = (0, 0);
        for (; await outbox.ReadNextAsync(Cancel) is { } batch; batches++)
        {
            Assert.True(batch.IsComplete);
            Assert.InRange(batch.Entries.Sum(e => e.RowJson.Length), 1, SiteOutbox.MaxBytes);
            Assert.Equal(2 * Read(batch, "documents").Count, Read(batch, "document_lines").Count);
            Assert.Equal("audit_ends", batch.Entries[^1].Table);
            sales += Read(batch, "documents").Count;
            await outbox.ConfirmAsync(batch.Last, Cancel);
        }

        Assert.Equal(260, sales);
        Assert.InRange(batches, 2, 4);

        // Small changes reach the limit of events before the limit of bytes.
        for (var i = 0; i < SiteOutbox.MaxEvents + 1; i++) await till.SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), $"{i}", i, true)));
        var many = (await outbox.ReadNextAsync(Cancel))!;
        Assert.Equal((SiteOutbox.MaxEvents, true), (many.Entries.Count(e => e.Table == "events"), many.IsComplete));
    }

    [Fact]
    public async Task A_change_that_is_larger_than_a_batch_is_sent_in_parts_and_only_the_last_is_complete()
    {
        await using var till = await OpenAsync();
        await till.Site.Raw.ExecuteAsync(
            "WITH RECURSIVE s(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM s WHERE i < 9000) INSERT INTO contacts (contact_id, business_id, name, phone, search_text) SELECT 'C' || i, 'B', 'Name', NULL, 'name' FROM s");
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        var complete = new List<bool>();
        while (await outbox.ReadNextAsync(Cancel) is { } batch)
        {
            complete.Add(batch.IsComplete);
            await outbox.ConfirmAsync(batch.Last, Cancel);
        }

        Assert.True(complete.Count > 1);
        Assert.Equal([complete.Count - 1], complete.Select((c, i) => (c, i)).Where(c => c.c).Select(c => c.i));
    }

    [Fact]
    public async Task A_table_that_gets_a_new_column_sends_it_after_the_next_start()
    {
        await using var till = await OpenAsync();
        await till.Site.Raw.ExecuteAsync("ALTER TABLE contacts ADD COLUMN birthday TEXT NULL");
        await ((SqliteDatabase)till.Site.Database).PrepareAsync(till.Site.Modules.Structures, Cancel);
        var outbox = Outbox(till);
        await outbox.StartCopyAsync(Cancel);
        await ConfirmAllAsync(outbox);
        await till.Site.Raw.ExecuteAsync("UPDATE contacts SET birthday = '2000-01-31'");
        Assert.Equal("2000-01-31", Read((await outbox.ReadNextAsync(Cancel))!, "contacts").Single().GetProperty("birthday").GetString());
    }

    internal static async Task<Guid> SellAsync(Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    internal static SiteOutbox Outbox(Till till) => new((SqliteDatabase)till.Site.Database, till.Site.Business, till.Site.Site, till.Site.Time);

    private static async Task<long> ConfirmAllAsync(SiteOutbox outbox)
    {
        var last = 0L;
        while (await outbox.ReadNextAsync(Cancel) is { } batch) await outbox.ConfirmAsync(last = batch.Last, Cancel);
        return last;
    }

    private static async Task<List<SyncEntry>> ReadAllAsync(SiteOutbox outbox)
    {
        var entries = new List<SyncEntry>();
        while (await outbox.ReadNextAsync(Cancel) is { } batch)
        {
            entries.AddRange(batch.Entries);
            await outbox.ConfirmAsync(batch.Last, Cancel);
        }

        return entries;
    }

    private static List<JsonElement> Read(SyncBatch batch, string table) =>
        [.. batch.Entries.Where(e => e.Table == table).Select(e => JsonSerializer.Deserialize<JsonElement>(e.RowJson))];

    private async Task<Till> OpenAsync()
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.InstallAsync(new RestaurantModule());
        return await Till.OpenAsync(site, "restaurant");
    }

    private async Task<SqliteDatabase> OpenClothingAsync()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.InstallAsync(new ClothingModule());
        return (SqliteDatabase)site.Database;
    }
}
