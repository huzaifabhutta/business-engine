using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Items;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Items.Presentation;
using Engine.Runtime.Taxes;
using Engine.Storage.Sql;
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
    public async Task Whoever_knows_a_sign_in_name_finds_that_one_row_and_nothing_else()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        foreach (var name in new[] { "first", "second" })
            await site.Raw.ExecuteAsync($"INSERT INTO online_accounts VALUES ('{site.Business}', '{Guid.NewGuid()}', '{site.Site}', '{name}', '', '', 0, '')", site.Business);

        await using var connection = await site.Raw.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(CancellationToken.None);
        var session = new SqlSession(connection, transaction);
        async Task<List<string>> FindAsync(string name)
        {
            await session.QueryAsync("SELECT set_config('engine.sought', @name, true)", _ => 0, CancellationToken.None, ("name", name));
            return await session.QueryAsync("SELECT sign_in_name FROM online_accounts", r => r.GetString(0), CancellationToken.None);
        }

        Assert.Equal(["first"], await FindAsync("first"));
        Assert.Equal(0, await session.ExecuteAsync("UPDATE online_accounts SET password_hash = 'x'", CancellationToken.None));
        Assert.Empty(await FindAsync("fir%"));
        Assert.Empty(await FindAsync(string.Empty));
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
        site.Submission = Sample.Submission;
        var till = await Till.OpenAsync(site);
        await till.SendAsync(new SignIn(TestSite.OwnerPin));
        await till.SendAsync(new SaveTaxConnection(Sample.Submission.Registrations, Sample.Submission.Classifications));
        var payment = Guid.NewGuid();
        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Raast, 100)) { PaymentId = payment });
        await till.SendAsync(new IssuePaymentSlip(payment, ReceiptMedium.Paper));
        for (var i = 1; i <= sales; i++)
        {
            // Every sale has its own day, and a day can be closed only once it has started.
            if (i > 1) site.Time.Now += TimeSpan.FromDays(1);
            await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
            var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204));
            await till.SendAsync(new CompleteSale(sale));
            await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
            await till.SendAsync(new StartTaxRequest(sale.SaleId, "100001", "{}"));
            await till.SendAsync(new QueueJob("back", "Title", [new JobLine(1, "Text", null)]));
            await till.SendAsync(new CloseDay(new DateOnly(2026, 12, 27 + i), [new(site.Device, 2_000)]));
        }

        var advance = Till.Pay(PaymentMethod.Cash, 500);
        var order = OrderTests.Draft(till) with { Advances = [advance] };
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, advance, Till.Pay(PaymentMethod.Cash, 1_588))));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOut));
        site.Role = StaffRole.Owner;
        await till.SendAsync(new DescribeItem(till.Large.ItemId, "For two"));
        await till.SendAsync(new ApproveDiscount(Guid.NewGuid(), 500, "Regular customer"));

        // Most of these are filled by no command of a site. They belong to the cloud and to sending records there.
        await site.Raw.ExecuteAsync(
            $"""
            INSERT INTO cash_offers VALUES ('{business}', '{business}', '{business}', '');
            INSERT INTO outbox VALUES ('{business}', '{business}', 1, 'items', 0, '', 1);
            INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count) VALUES ('{business}', '{business}', 0, 0);
            INSERT INTO site_health VALUES ('{business}', '{business}', '{business}', '1.0.0', NULL, NULL, NULL, 0, '');
            INSERT INTO settings_versions VALUES ('{business}', 0);
            INSERT INTO settings_changes VALUES ('{business}', 'items', '1', NULL, 1, 0, '');
            INSERT INTO online_accounts VALUES ('{business}', '{business}', '{business}', '{business}', '', '', 0, '');
            INSERT INTO online_receipts VALUES ('{Guid.NewGuid()}', '{business}', '{business}', '{business}', '', '', '{business}', '');
            INSERT INTO connection_codes VALUES ('{business}', '{business}', '{business}', '{business}', '', NULL);
            INSERT INTO support_permissions VALUES ('{business}', '{business}', '{business}', '{business}', '{business}', '', '', 1);
            INSERT INTO support_visits VALUES ('{business}', '{business}', '{business}', '{business}', '', '', '', '');
            INSERT INTO settlements VALUES ('{business}', '{business}', '{business}', '', '', 0, '', '', 1, '', '{business}', '');
            INSERT INTO settlement_decisions VALUES ('{business}', 1, '{business}', '', '{business}', NULL, NULL, NULL, '', '{business}', '');
            INSERT INTO settlement_terms VALUES ('{business}', '', '', 0, 0, 0);
            INSERT INTO order_requests VALUES ('{Guid.NewGuid()}', '{business}', '{business}', 'Requested', 1, '', '', NULL, NULL, '', NULL);
            INSERT INTO waiting_requests VALUES ('{Guid.NewGuid()}', '{business}', '{business}', '', '', '', NULL, NULL, NULL);
            INSERT INTO site_licence VALUES ('{business}', '{business}', '', '');
            INSERT INTO page_layouts VALUES ('{business}', '{business}', 'dashboard', NULL);
            INSERT INTO issued_licences VALUES ('{business}', '{business}', NULL, 0, 1, NULL, NULL, NULL);
            INSERT INTO site_recovery_keys VALUES ('{business}', '{business}', '', '', '');
            INSERT INTO owner_questions VALUES ('{Guid.NewGuid()}', '{business}', '{business}', '{business}', 1, '', '');
            INSERT INTO owner_answers VALUES ('{Guid.NewGuid()}', '{business}', '{business}', '', '{business}', '', '');
            INSERT INTO customer_calls VALUES ('{Guid.NewGuid()}', '{business}', '{business}', '', '', NULL, '');
            INSERT INTO online_invitations VALUES ('{business}', '{business}', '{business}', '', '', '');
            INSERT INTO sync_sites (business_id, site_id, key_hash, last_number, last_fingerprint, is_complete) VALUES ('{business}', '{business}', '', 0, '', 1);
            """,
            business);
    }
}
