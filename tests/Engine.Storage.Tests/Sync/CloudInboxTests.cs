using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Menu;

namespace Engine.Storage.Tests.Sync;

public sealed class CloudInboxTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_cloud_has_every_row_of_the_site_and_its_reports_are_the_same()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await WorkAsync(pair.Till);
        await pair.SendAllAsync();
        await pair.CheckSameAsync();

        var day = new DateOnly(2026, 12, 28);
        foreach (var report in new[] { "SalesSummary", "SalesByItem", "Payments", "Tax", "DailyClosing", "Exceptions", "Stock", "restaurant.sales-by-dish" })
        {
            var ask = new RunReport(report, [pair.Till.Site.Site], day, day);
            var (here, there) = (await pair.Till.Site.AskAsync(ask), await pair.AskCloudAsync(ask));
            Assert.NotEmpty(here.Rows);
            Assert.Equal(here.Rows.Select(r => string.Join('|', r)), there.Rows.Select(r => string.Join('|', r)));
        }
    }

    [Fact]
    public async Task Repeats_change_nothing_and_a_gap_is_asked_for()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        var batches = new List<SyncBatch>();
        for (var i = 0; i < 4; i++)
        {
            await SiteOutboxTests.SellAsync(pair.Till);
            batches.Add((await pair.Outbox.ReadNextAsync(Cancel))!);
            await pair.Outbox.ConfirmAsync(batches[^1].Last, Cancel);
        }

        // The second comes before the first.
        Assert.Equal(batches[0].First - 1, (await pair.ReceiveAsync(batches[1])).LastNumber);
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));

        Assert.Equal(batches[0].Last, (await pair.ReceiveAsync(batches[0])).LastNumber);
        Assert.Equal(batches[1].Last, (await pair.ReceiveAsync(batches[1])).LastNumber);
        foreach (var old in new[] { batches[0], batches[1], batches[3] }) Assert.Equal(batches[1].Last, (await pair.ReceiveAsync(old)).LastNumber);
        Assert.Equal(2, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));

        // One that is partly known adds only the rest.
        var wide = batches[1] with { Entries = [.. batches[1].Entries, .. batches[2].Entries, .. batches[3].Entries] };
        Assert.Equal(batches[3].Last, (await pair.ReceiveAsync(wide)).LastNumber);
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task What_the_cloud_already_has_is_not_saved_again()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await SiteOutboxTests.SellAsync(pair.Till);
        var first = (await pair.Outbox.ReadNextAsync(Cancel))!;
        await pair.ReceiveAsync(first);
        await pair.Cloud.TamperAsync("document_payments", "DELETE FROM document_payments");

        await SiteOutboxTests.SellAsync(pair.Till);
        var both = (await pair.Outbox.ReadNextAsync(Cancel))!;
        Assert.Equal(first.First, both.First);
        await pair.ReceiveAsync(both);
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM document_payments"));
    }

    [Fact]
    public async Task The_cloud_knows_when_only_a_part_of_a_change_has_arrived()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var batch = (await pair.Outbox.ReadNextAsync(Cancel))!;
        await pair.ReceiveAsync(batch with { Entries = [.. batch.Entries.Take(3)], IsComplete = false });
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT is_complete FROM sync_sites"));
        await pair.ReceiveAsync(batch);
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>("SELECT is_complete FROM sync_sites"));
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task Rows_that_change_several_times_in_one_batch_end_as_they_are_at_the_site()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var till = pair.Till;
        var code = till.Large.Code;
        await till.SendAsync(new Runtime.Items.SaveItem(till.Large with { Code = "X" }));
        await till.SendAsync(new Runtime.Items.SaveItem(till.Small with { Code = code }));
        await till.SendAsync(new Runtime.Items.SaveItem(till.Large with { Code = "Y" }));
        var group = await till.SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), "کڑاہی", 1, true)));
        var extra = new Extra(Guid.NewGuid(), "Butter", 125, true, [group]);
        await till.SendAsync(new SaveExtra(extra));
        await till.SendAsync(new SaveExtra(extra with { GroupIds = [] }));

        // Directly after each other, with nothing in between.
        await till.Site.Raw.ExecuteAsync("UPDATE contacts SET name = 'First'; UPDATE contacts SET name = 'Second'");
        await pair.SendAllAsync();
        await pair.CheckSameAsync();
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM restaurant_extra_groups"));
    }

    [Fact]
    public async Task A_cloud_that_lost_records_gets_a_complete_copy()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await WorkAsync(pair.Till);
        await pair.SendAllAsync();
        await using var second = await SyncPair.OpenAsync(server);

        // An empty cloud asks for everything. Only a complete copy can give that.
        await SiteOutboxTests.SellAsync(pair.Till);
        await second.Inbox.AllowAsync(pair.Sender.BusinessId, pair.Sender.SiteId, SyncPair.Key, Cancel);
        var next = (await pair.Outbox.ReadNextAsync(Cancel))!;
        Assert.Equal(0, (await second.Inbox.ReceiveAsync(pair.Sender, next, Cancel)).LastNumber);

        await pair.Outbox.StartCopyAsync(Cancel);
        await pair.SendAllAsync();
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task Only_the_site_with_its_key_and_its_first_computer_can_send()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var batch = (await pair.Outbox.ReadNextAsync(Cancel))!;
        var sender = pair.Sender;
        Assert.Equal("sync.unknown-site", await RefusalAsync(pair, batch, sender with { Key = new SecretText(new string('x', 64)) }));
        Assert.Equal("sync.unknown-site", await RefusalAsync(pair, batch, sender with { SiteId = Guid.NewGuid() }));
        Assert.Equal("sync.unknown-site", await RefusalAsync(pair, batch, sender with { BusinessId = Guid.NewGuid() }));
        await pair.ReceiveAsync(batch);
        Assert.Equal("sync.other-computer", await RefusalAsync(pair, batch, sender with { NodeId = Guid.NewGuid() }));

        // A new key is for a new computer.
        var key = new SecretText(new string('n', 64));
        await pair.Inbox.AllowAsync(sender.BusinessId, sender.SiteId, key, Cancel);
        Assert.Equal("sync.unknown-site", await RefusalAsync(pair, batch, sender));
        Assert.Equal(batch.Last, (await pair.ReceiveAsync(batch, sender with { Key = key, NodeId = Guid.NewGuid() })).LastNumber);
    }

    [Fact]
    public async Task Records_that_cannot_be_right_are_refused_and_nothing_of_the_batch_is_saved()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await SiteOutboxTests.SellAsync(pair.Till);
        var good = (await pair.Outbox.ReadNextAsync(Cancel))!;
        var sale = good.Entries.Single(e => e.Table == "documents");
        var own = pair.Sender.BusinessId.ToString().ToUpperInvariant();
        var ownSite = pair.Sender.SiteId.ToString().ToUpperInvariant();
        Assert.Contains(own, sale.RowJson, StringComparison.Ordinal);

        foreach (var (code, bad) in new[]
        {
            ("sync.other-site", sale with { RowJson = sale.RowJson.Replace(own, Guid.NewGuid().ToString(), StringComparison.Ordinal) }),
            ("sync.other-site", sale with { RowJson = sale.RowJson.Replace(ownSite, Guid.NewGuid().ToString(), StringComparison.Ordinal) }),
            ("sync.other-site", new SyncEntry("items", false, "{\"name\":\"No business\"}")),
            ("sync.cloud-too-old", sale with { Table = "future_table" }),
            ("sync.cloud-too-old", sale with { Table = "staff_pins" }),
            ("sync.cloud-too-old", sale with { RowJson = $$"""{"business_id":"{{own}}","kind) VALUES (1); --":1}""" }),
            ("sync.finished-record", sale with { IsRemoved = true }),
        })
        {
            Assert.Equal(code, await RefusalAsync(pair, good with { Entries = [.. good.Entries, bad] }));
        }

        // An old copy of the database counts on from the same number with other records.
        Assert.Equal("sync.records-differ", await RefusalAsync(pair, good with { PreviousFingerprint = "other" }));
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        await pair.ReceiveAsync(good);
        Assert.Equal("sync.records-differ", await RefusalAsync(pair, good with { Entries = [.. good.Entries.SkipLast(1), sale] }));
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task Text_that_the_cloud_cannot_store_is_refused_at_the_site()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        Assert.Equal("command.invalid-text", await pair.Till.RefusalAsync(new SaveContact(Guid.NewGuid(), "A\0B", null)));
        foreach (var name in new[] { "\\u0000", "\\", "'); --", "\u200fکڑاہی 🍲", "\u0001\t\n" })
            await pair.Till.SendAsync(new SaveContact(Guid.NewGuid(), $"Name {name}", null));
        await pair.SendAllAsync();
        await pair.CheckSameAsync();
    }

    /// <summary>A little of everything that a site records.</summary>
    internal static async Task WorkAsync(Till till)
    {
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        var onCredit = till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204));
        await till.SendAsync(new CompleteSale(onCredit));
        await till.SendAsync(new IssueReceipt(onCredit.SaleId, ReceiptMedium.Paper));
        await till.SendAsync(new IssueReceipt(onCredit.SaleId, ReceiptMedium.Paper));
        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, new Payment(PaymentMethod.Raast, 204, "R-1")));
        ReturnLine[] lines = [new(onCredit.Lines[1].LineId, 1, true)];
        var price = await till.Site.AskAsync(new PriceReturn(onCredit.SaleId, lines));
        await till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), onCredit.SaleId, lines, [Till.Pay(PaymentMethod.Cash, price.Total)], "Burnt")));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, (await till.Site.AskAsync(new PriceSale(till.Example().Lines, 100))).Digital.Total))));
        var open = await till.Site.AskAsync(new ReadOpenDay());
        await till.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 6_900))]));
    }

    private static async Task<string> RefusalAsync(SyncPair pair, SyncBatch batch, SyncIdentity? sender = null) =>
        (await Assert.ThrowsAsync<RefusedException>(() => pair.ReceiveAsync(batch, sender))).Code;
}
