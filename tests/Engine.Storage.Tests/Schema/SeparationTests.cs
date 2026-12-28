using Engine.Contracts.Cash;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Npgsql;

namespace Engine.Storage.Tests.Schema;

public sealed class SeparationTests(PostgresServer server)
{
    [Fact]
    public async Task A_query_without_a_filter_sees_only_its_own_business()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        var (own, other) = (Guid.NewGuid(), Guid.NewGuid());
        await FillAsync(site, own, sales: 1);
        await FillAsync(site, other, sales: 2);

        foreach (var table in await TablesAsync(site))
        {
            var count = $"SELECT COUNT(*) FROM {table}";
            var all = await site.Raw.ReadAsync<long>(count);
            var mine = await site.Raw.ReadAsAppAsync<long>(count, own);
            var theirs = await site.Raw.ReadAsAppAsync<long>(count, other);

            Assert.True(mine > 0 && theirs > 0, $"{table} was not filled, so it was not tested.");
            Assert.True(mine + theirs == all, $"{table} shows rows of another business.");
            Assert.True(await site.Raw.ReadAsAppAsync<long>($"{count} WHERE business_id = '{other}'", own) == 0, $"{table} can be asked for another business.");
            Assert.True(await site.Raw.ReadAsAppAsync<long>(count, null) == 0, $"{table} shows rows when no business was chosen.");
        }
    }

    [Fact]
    public async Task A_row_cannot_be_added_for_another_business()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        await FillAsync(site, site.Business, sales: 1);

        foreach (var table in await TablesAsync(site))
        {
            var copy = $"INSERT INTO {table} SELECT (json_populate_record(t, json_build_object('business_id', '{Guid.NewGuid()}'))).* FROM {table} t";
            var refusal = await Assert.ThrowsAsync<PostgresException>(() => site.Raw.ExecuteAsync(copy, site.Business));
            Assert.Contains("row-level security", refusal.MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_program_cannot_switch_the_separation_off()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        foreach (var sql in new[] { "ALTER TABLE documents DISABLE ROW LEVEL SECURITY", "DROP POLICY documents_one_business ON documents", "ALTER ROLE engine_app BYPASSRLS" })
            await Assert.ThrowsAsync<PostgresException>(() => site.Raw.ExecuteAsync(sql, site.Business));
    }

    /// <summary>Every table, except the list of structure steps, which holds no business data and is closed to the program.</summary>
    private static async Task<string[]> TablesAsync(TestSite site)
    {
        var tables = await site.Raw.ReadAsync<string>(
            "SELECT string_agg(tablename, ',' ORDER BY tablename) FROM pg_tables WHERE schemaname = 'public' AND tablename <> 'structure_steps'");
        return tables.Split(',');
    }

    /// <summary>Uses every command, so that every table has rows.</summary>
    private static async Task FillAsync(TestSite site, Guid business, int sales)
    {
        site.SwitchTo(business);
        var till = await Till.OpenAsync(site);
        await till.SendAsync(new SignIn(TestSite.OwnerPin));
        for (var i = 1; i <= sales; i++)
        {
            await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
            var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204));
            await till.SendAsync(new CompleteSale(sale));
            await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
            await till.SendAsync(new QueueJob("back", "Title", [new JobLine(1, "Text", null)]));
            await till.SendAsync(new CloseDay(new DateOnly(2026, 12, 27 + i), [new(site.Device, 2_000)]));
        }

        // No command fills these. They belong to sending records to the cloud.
        await site.Raw.ExecuteAsync(
            $"""
            INSERT INTO outbox VALUES ('{business}', '{business}', 1, 'items', 0, '', 1);
            INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count) VALUES ('{business}', '{business}', 0, 0);
            INSERT INTO settings_versions VALUES ('{business}', 0);
            INSERT INTO settings_changes VALUES ('{business}', 'items', '1', NULL, 1, 0, '');
            INSERT INTO sync_sites (business_id, site_id, key_hash, last_number, last_fingerprint, is_complete) VALUES ('{business}', '{business}', '', 0, '', 1);
            """,
            business);
    }
}
