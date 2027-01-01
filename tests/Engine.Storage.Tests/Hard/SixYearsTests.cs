using System.Data.Common;
using System.Text.RegularExpressions;
using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Hard;

/// <summary>The law wants sales to be kept for years. The simplest rule is that the program cannot delete one at all.</summary>
public sealed partial class SixYearsTests(PostgresServer server)
{
    // Everything that proves a sale.
    private static readonly string[] Proof =
        ["documents", "document_lines", "document_payments", "document_tax", "receipt_issues", "cash_entries", "stock_entries", "customer_entries", "day_closings", "cash_closings", "events", "audit_entries"];

    [Fact]
    public async Task Neither_the_site_nor_the_cloud_can_delete_a_sale_of_any_age()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DoAsync(pair.Till);
        pair.Till.Site.Time.Now += TimeSpan.FromDays(7 * 366);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();

        foreach (var database in new[] { pair.Till.Site.Raw, pair.Cloud })
        {
            foreach (var table in Proof)
            {
                var count = await database.ReadAsync<int>($"SELECT COUNT(*) FROM {table}");
                Assert.True(count > 0, $"The sample has nothing in {table}.");
                foreach (var condition in new[] { "1 = 1", OldestOnly(table) })
                {
                    var refusal = await Assert.ThrowsAnyAsync<DbException>(() => database.ExecuteAsync($"DELETE FROM {table} WHERE {condition}", pair.Sender.BusinessId));
                    Assert.Matches("protected|permission denied", refusal.Message);
                }

                Assert.Equal(count, await database.ReadAsync<int>($"SELECT COUNT(*) FROM {table}"));
            }
        }

        static string OldestOnly(string table) => table switch
        {
            "audit_entries" => "written_at < '2027-01-01'",
            _ when table.StartsWith("document_", StringComparison.Ordinal) => "document_id IN (SELECT document_id FROM documents WHERE business_date < '2027-01-01')",
            _ => "business_date < '2027-01-01'",
        };
    }

    [Fact]
    public async Task A_site_cannot_make_the_cloud_delete_a_sale()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.Till.SendAsync(new CompleteSale(pair.Till.Example(Engine.Storage.Tests.Sales.Till.Pay(PaymentMethod.Cash, 2_204))));
        var batches = await pair.SendAllAsync();
        var last = batches[^1];
        foreach (var row in batches.SelectMany(b => b.Entries).Where(e => Proof.Contains(e.Table)))
        {
            var removal = new SyncBatch(last.Last + 1, last.Entries[^1].CalculateFingerprint(last.Last), false, true, [row with { IsRemoved = true }]);
            var refusal = await Assert.ThrowsAsync<RefusedException>(() => pair.ReceiveAsync(removal));
            Assert.Equal("sync.finished-record", refusal.Code);
        }

        await pair.CheckSameAsync();
    }

    [Fact]
    public void The_program_deletes_only_from_tables_that_prove_nothing()
    {
        var found = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".sql", StringComparison.Ordinal)) && !f.Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(f => Deletion().Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Groups[2].Value}")).Distinct().Order(StringComparer.Ordinal);

        // Settings, links between them, and lists of work that is done. Names in braces are tables of settings, and the database decides about them.
        // SqlRecoveryStore replaces what modules keep about an open order, such as what the kitchen has. It leaves out protected tables.
        Assert.Equal(
            [
                "CloudTable.cs: {Name}", "CostStore.cs: restaurant_costs", "MenuStore.cs: restaurant_extra_groups", "PaidTableStore.cs: restaurant_paid_tables", "PlaceStore.cs: restaurant_place_groups", "SentStore.cs: restaurant_sent",
                "SettingsReplacer.cs: {table}", "SiteOutbox.cs: outbox", "SqlCallStore.cs: customer_calls", "SqlCashStore.cs: cash_offers", "SqlItemStore.cs: sold_out", "SqlOnlineStore.cs: online_invitations",
                "SqlRecoveryStore.cs: {table}", "SqlWaitingStore.cs: waiting_requests", "TableStore.cs: restaurant_room_parts", "TeamRecordsAccess.cs: team_sign_ins",
            ],
            found);
    }

    private static string Root
    {
        get
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(folder!.FullName, "BusinessEngine.slnx"))) folder = folder.Parent;
            return folder.FullName;
        }
    }

    /// <summary>"TRUNCATE ON" belongs to a rule that refuses it.</summary>
    [GeneratedRegex(@"(DELETE FROM|TRUNCATE(?: TABLE)?|DROP TABLE)\s+(?!ON\b)([\w{}]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Deletion();
}
