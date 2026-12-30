using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Items;
using Engine.Runtime.Recovery;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Recovery;

public sealed class RecoverRecordsTests(PostgresServer server)
{
    private static readonly DateOnly First = new(2026, 12, 28);

    [Fact]
    public async Task Everything_the_old_computer_had_not_sent_is_here_once_however_often_it_is_repeated()
    {
        await using var pair = await ReplacedPair.OpenAsync(server, daysLater: 1);
        await MixedWork.DineAsync(pair.Old);
        await MixedWork.InvoiceAsync(pair.Old);
        await MixedWork.DoAsync(pair.Old);
        var old = await ReplacedPair.ReadRowsAsync(pair.Old.Site);
        var own = pair.Old.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await pair.New.SendAsync(new CompleteSale(own));

        var added = await pair.RecoverAsync();
        CheckAdded(5, added);
        var now = await ReplacedPair.ReadRowsAsync(pair.New);

        // Settings belong to the new computer, work jobs were printed, and the health is that of another computer. What was sold out then may be here now.
        string[] left = ["site_settings", "items", "item_descriptions", "sold_out", "jobs", "site_health", "restaurant_menu_groups", "restaurant_dishes", "restaurant_sizes",
            "restaurant_extras", "restaurant_extra_groups", "restaurant_areas", "restaurant_tables", "restaurant_places", "restaurant_place_groups", "restaurant_costs",
            "restaurant_room_parts"];
        foreach (var (table, rows) in old.Where(t => !left.Contains(t.Key)))
        {
            Assert.NotEmpty(rows);
            Assert.True(rows.IsSubsetOf(now[table]), $"{table}: {rows.Except(now[table]).FirstOrDefault()} is missing.");
        }

        Assert.Equal(6, now["documents"].Count);
        Assert.Single(now["day_closings"]);
        foreach (var report in new[] { "SalesSummary", "Payments", "Tax", "DailyClosing", "Exceptions" })
            Assert.Equal(await ReadReportAsync(pair.Old.Site, report, First), await ReadReportAsync(pair.New, report, First));

        // The log of the old computer is complete too, and nobody changed it on the way.
        Assert.Equal(
            await pair.Old.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries"),
            await pair.New.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries WHERE node_id <> (SELECT node_id FROM audit_entries WHERE action = 'site.records-recovered')"));
        const string End = "SELECT MAX(sequence) || ' ' || fingerprint FROM audit_ends";
        var node = pair.Old.Site.Raw.Id((await pair.ReadUnsentAsync()).Nodes.Single());
        Assert.Equal(await pair.Old.Site.Raw.ReadAsync<string>(End), await pair.New.Raw.ReadAsync<string>($"{End} WHERE node_id = '{node}'"));
        Assert.Equal(1, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM events WHERE type = 'site.records-recovered'"));

        // Nothing is printed again.
        Assert.NotEmpty(old["jobs"]);
        Assert.Empty(now["jobs"]);
        Assert.NotEmpty(old["sold_out"]);
        Assert.Empty(now["sold_out"]);

        for (var i = 0; i < 2; i++)
        {
            CheckAdded(0, await pair.RecoverAsync());
            var again = await ReplacedPair.ReadRowsAsync(pair.New);
            foreach (var (table, rows) in now) Assert.True(rows.SetEquals(again[table]), $"{table} changed.");
        }

        // The new computer goes on, and both kinds of sales can be given back.
        await pair.New.SendAsync(new CompleteSale(pair.Old.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
    }

    [Fact]
    public async Task A_closed_day_does_not_change_and_late_sales_count_for_the_open_day()
    {
        await using var pair = await ReplacedPair.OpenAsync(server);
        await SellAsync(pair.Old.Site, pair);
        await SellAsync(pair.Old.Site, pair);
        await CloseAsync(pair.Old.Site);
        pair.Wait(TimeSpan.FromHours(1));
        await SellAsync(pair.New, pair);
        await CloseAsync(pair.New);
        string[] reports = ["SalesSummary", "Payments", "Tax", "DailyClosing"];
        var before = new List<string>();
        foreach (var report in reports) before.AddRange(await ReadReportAsync(pair.New, report, First));

        pair.Wait(TimeSpan.FromDays(1));
        var added = await pair.RecoverAsync();
        Assert.Equal((2, 2, 1), (added.Documents, added.MovedDocuments, added.LostClosings));
        var after = new List<string>();
        foreach (var report in reports) after.AddRange(await ReadReportAsync(pair.New, report, First));
        Assert.Equal(before, after);
        Assert.Equal(1, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM day_closings"));

        // All that belongs to a sale moves with it, and it still shows when it happened.
        foreach (var table in new[] { "documents", "cash_entries", "stock_entries" })
        {
            Assert.Equal(2, await pair.New.Raw.ReadAsync<int>(
                $"SELECT COUNT(DISTINCT document_id) FROM {table} WHERE business_date = '2026-12-29' AND document_id IN (SELECT document_id FROM documents WHERE completed_at LIKE '2026-12-28%')"));
        }

        var again = await pair.RecoverAsync();
        Assert.Equal((0, 0, 1), (again.Documents, again.MovedDocuments, again.LostClosings));
        await CloseAsync(pair.New);
    }

    [Fact]
    public async Task A_day_on_which_the_new_computer_already_worked_stays_open()
    {
        await using var pair = await ReplacedPair.OpenAsync(server);
        await SellAsync(pair.Old.Site, pair);
        await CloseAsync(pair.Old.Site);
        await SellAsync(pair.New, pair);
        var added = await pair.RecoverAsync();
        Assert.Equal((1, 0, 1), (added.Documents, added.MovedDocuments, added.LostClosings));
        Assert.Equal(First, (await pair.New.AskAsync(new ReadOpenDay())).BusinessDate);
        Assert.Equal(2, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents WHERE business_date = '2026-12-28'"));
        await CloseAsync(pair.New);
    }

    [Fact]
    public async Task What_the_kitchen_has_follows_the_order_that_counts()
    {
        const string Quantities = "SELECT group_concat(quantity_thousandths) FROM (SELECT quantity_thousandths FROM restaurant_sent WHERE order_id = '{0}' ORDER BY 1)";
        await using var pair = await ReplacedPair.OpenAsync(server, async till =>
        {
            await MixedWork.DineAsync(till);
            var first = (await till.Site.AskAsync(new ListOpenOrders())).Single().Content;
            await till.SendAsync(new PlaceOrder(first with { OrderId = Guid.NewGuid(), Lines = [first.Lines[0] with { LineId = Guid.NewGuid() }] }));
        });
        var open = (await pair.New.AskAsync(new ListOpenOrders())).OrderBy(o => o.Content.OrderId).ToArray();
        var (untouched, changed) = (open[0], open[1]);
        foreach (var order in open)
        {
            // The guests sent one dish back and took another one.
            var line = order.Content.Lines[0];
            await pair.Old.SendAsync(new ChangeOrder(order.Content with { Lines = [line with { LineId = Guid.NewGuid(), Quantity = 5 }] }, order.Version) { Reason = "Too spicy" });
        }

        await pair.New.SendAsync(new ChangeOrder(changed.Content with { Lines = [changed.Content.Lines[0] with { Quantity = 3 }] }, changed.Version));
        await pair.RecoverAsync();
        Task<string> SentAsync(TestSite site, OrderInfo order) =>
            site.Raw.ReadAsync<string>(Quantities.Replace("{0}", site.Raw.Id(order.Content.OrderId), StringComparison.Ordinal));
        Assert.Equal("5000", await SentAsync(pair.Old.Site, untouched));
        Assert.Equal("5000", await SentAsync(pair.New, untouched));
        Assert.Equal("3000", await SentAsync(pair.New, changed));
    }

    [Fact]
    public async Task An_order_that_someone_changed_here_stays_and_every_other_one_continues_as_the_old_computer_left_it()
    {
        Guid changed = default, paidThere = default, paidTwice = default, only = Guid.NewGuid();
        await using var pair = await ReplacedPair.OpenAsync(server, async till =>
        {
            changed = await PlaceAsync(till.Site, till, Guid.NewGuid());
            paidThere = await PlaceAsync(till.Site, till, Guid.NewGuid());
            paidTwice = await PlaceAsync(till.Site, till, Guid.NewGuid());
        });
        await PlaceAsync(pair.Old.Site, pair.Old, only);
        await ChangeAsync(pair.Old.Site, pair.Old, changed, 3);
        await PayAsync(pair.Old.Site, paidThere);
        var sale = await PayAsync(pair.Old.Site, paidTwice);
        await ReturnAsync(pair.Old.Site, sale);
        await ChangeAsync(pair.New, pair.Old, changed, 7);
        await PayAsync(pair.New, paidTwice);

        var added = await pair.RecoverAsync();
        Assert.Equal((3, 2), (added.Documents, added.KeptOrders));

        // Both sales of the order that was paid twice are there, and what was given back belongs to the right one.
        Assert.Equal(2, await pair.New.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM documents WHERE kind = 'Sale' AND order_id = '{pair.New.Raw.Id(paidTwice)}'"));
        Assert.Equal(pair.New.Raw.Id(sale), await pair.New.Raw.ReadAsync<string>(
            "SELECT s.document_id FROM document_lines r JOIN document_lines s ON s.line_id = r.original_line_id"));
        var open = await pair.New.AskAsync(new ListOpenOrders());
        Assert.Equal(new[] { changed, only }.Order(), open.Select(o => o.Content.OrderId).Order());
        Assert.Equal(7, open.Single(o => o.Content.OrderId == changed).Content.Lines[0].Quantity);

        // A second run finds the same two, and still changes nothing.
        await ChangeAsync(pair.New, pair.Old, only, 5);
        Assert.Equal(3, (await pair.RecoverAsync()).KeptOrders);
        Assert.Equal(5, (await pair.New.AskAsync(new ListOpenOrders())).Single(o => o.Content.OrderId == only).Content.Lines[0].Quantity);
    }

    [Fact]
    public async Task An_invoice_is_paid_if_either_computer_noted_the_money()
    {
        Guid there = default, here = default, both = default;
        await using var pair = await ReplacedPair.OpenAsync(server, async till =>
        {
            there = await IssueAsync(till);
            here = await IssueAsync(till);
            both = await IssueAsync(till);
        });
        foreach (var invoice in new[] { there, both }) await ReceiveAsync(pair.Old.Site, invoice);
        foreach (var invoice in new[] { here, both }) await ReceiveAsync(pair.New, invoice);

        for (var i = 0; i < 2; i++)
        {
            await pair.RecoverAsync();
            Assert.Equal(3, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM invoice_states WHERE state = 'Paid'"));
            Assert.Equal(3, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM received_payments"));
            Assert.Empty(await pair.New.AskAsync(new ListOpenOrders()));
        }

        static async Task<Guid> IssueAsync(Till till)
        {
            var order = Order(till, Guid.NewGuid(), 1);
            await till.SendAsync(new PlaceOrder(order));
            return (await till.SendAsync(new IssueInvoice(new SaleDraft(
                Guid.NewGuid(), order.OrderId, order.Lines, 0, [Till.Pay(PaymentMethod.Cash, (await till.Site.AskAsync(new PriceSale(order.Lines, 0))).Cash.Total)])))).SaleId;
        }

        static async Task ReceiveAsync(TestSite site, Guid invoice) => await site.SendAsync(new ReceiveInvoicePayment(
            invoice, [Till.Pay(PaymentMethod.Cash, (await site.AskAsync(new PriceInvoice(invoice))).Cash.Total)], Guid.NewGuid()));
    }

    [Fact]
    public async Task A_customer_who_was_changed_here_stays_and_what_they_owe_is_added_up()
    {
        Guid other = Guid.NewGuid();
        await using var pair = await ReplacedPair.OpenAsync(server, till => till.SendAsync(new SaveContact(other, "Sana", "1")));
        await pair.Old.SendAsync(new SaveContact(pair.Old.Customer, "Bilal at the old one", "2"));
        await pair.Old.SendAsync(new SaveContact(other, "Sana Khan", "3"));
        await pair.New.SendAsync(new SaveContact(pair.Old.Customer, "Bilal Ahmed", "4"));
        foreach (var site in new[] { pair.Old.Site, pair.New })
            await site.SendAsync(new CompleteSale(pair.Old.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));

        await pair.RecoverAsync();
        Assert.Equal("Bilal Ahmed", await pair.New.Raw.ReadAsync<string>("SELECT name FROM contacts WHERE phone = '4'"));
        Assert.Equal("Sana Khan", await pair.New.Raw.ReadAsync<string>("SELECT name FROM contacts WHERE phone = '3'"));
        Assert.Equal(440_800, await pair.New.Raw.ReadAsync<long>("SELECT SUM(change_paisa) FROM customer_entries"));
    }

    [Fact]
    public async Task A_tax_number_that_only_the_old_computer_knew_is_taken_over_so_that_nothing_is_sent_twice()
    {
        var sales = new List<Guid>();
        await using var pair = await ReplacedPair.OpenAsync(server, async till =>
        {
            for (var i = 0; i < 5; i++) sales.Add(await SellAsync(till.Site, till));

            // The cloud heard that this one was sent, but not what the authority answered.
            await till.SendAsync(new StartTaxRequest(sales[4], "100001", "{}"));
        });
        var (answered, doubtful, unanswered, twice, waiting) = (sales[0], sales[1], sales[2], sales[3], sales[4]);
        await pair.Old.SendAsync(new RecordTaxResult(waiting, new TaxResult(TaxStatus.Issued, "9000005", null, null), "{}"));
        await AnswerAsync(pair.Old.Site, answered, "9000001");
        await AnswerAsync(pair.Old.Site, doubtful, "9000002");
        await pair.Old.SendAsync(new StartTaxRequest(unanswered, "100001", "{}"));
        await AnswerAsync(pair.Old.Site, twice, "9000004");

        // Meanwhile the new computer gave up on one and sent another one again.
        await pair.New.SendAsync(new StartTaxRequest(doubtful, "100001", "{}"));
        await pair.New.SendAsync(new RecordTaxResult(doubtful, new TaxResult(TaxStatus.Uncertain, null, null, "tax.no-answer"), null));
        await AnswerAsync(pair.New, twice, "9000099");

        var added = await pair.RecoverAsync();
        Assert.Equal((TaxStatus.Issued, "9000001"), await ResultAsync(pair.New, answered));
        Assert.Equal((TaxStatus.Issued, "9000002"), await ResultAsync(pair.New, doubtful));
        Assert.Equal(1, await pair.New.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM tax_exchanges WHERE status = 'Issued' AND document_id = '{pair.New.Raw.Id(waiting)}'"));
        Assert.Equal((TaxStatus.Issued, "9000099"), await ResultAsync(pair.New, twice));
        Assert.Equal(await pair.New.Raw.ReadAsync<string>($"SELECT invoice_number FROM documents WHERE document_id = '{pair.New.Raw.Id(twice)}'"), Assert.Single(added.TwiceNumbered));

        // The program finds the one without an answer at its next start, and does not send it by itself.
        await using var transaction = await pair.New.Database.BeginAsync(pair.New.Business, pair.New.Site, TestContext.Current.CancellationToken);
        Assert.Equal([unanswered], await transaction.Tax.ReadUnansweredAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_answer_that_the_old_computer_waited_for_is_not_waited_for_when_the_new_one_has_it()
    {
        Guid sale = default;
        await using var pair = await ReplacedPair.OpenAsync(server, async till => sale = await SellAsync(till.Site, till));
        await pair.Old.SendAsync(new StartTaxRequest(sale, "100001", "{}"));
        await AnswerAsync(pair.New, sale, "9000001");
        await pair.RecoverAsync();
        Assert.Equal((TaxStatus.Issued, "9000001"), await ResultAsync(pair.New, sale));
        Assert.Equal(0, await pair.New.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_exchanges WHERE status IS NULL"));
    }

    [Fact]
    public async Task Devices_and_settings_of_the_old_computer_change_nothing_here()
    {
        await using var pair = await ReplacedPair.OpenAsync(server);
        var phone = Guid.NewGuid();
        var here = pair.Old.Site.Device;
        pair.Old.Site.Device = phone;
        await pair.Old.SendAsync(new RequestDevice("Phone", new SecretText(new string('p', 64))));
        pair.Old.Site.Device = here;
        await pair.Old.SendAsync(new ApproveDevice(phone, "2"));
        await pair.Old.SendAsync(new SaveItem(pair.Old.Small with { Price = pair.Old.Large.Price }));

        var unsent = await pair.ReadUnsentAsync();
        Assert.Equal(1, unsent.SettingsCount);
        await pair.RecoverAsync();
        Assert.Equal("Blocked", await pair.New.Raw.ReadAsync<string>("SELECT state FROM devices WHERE name = 'Phone' AND station_code IS NULL"));
        Assert.Equal(5_000, await pair.New.Raw.ReadAsync<long>($"SELECT price_paisa FROM items WHERE code = 'S'"));
    }

    [Fact]
    public async Task Records_that_were_never_sent_to_a_cloud_are_refused_because_nobody_knows_what_is_missing()
    {
        await using var pair = await ReplacedPair.OpenAsync(server);
        await pair.Old.Site.Raw.ExecuteAsync("DELETE FROM sync_state");
        Assert.Equal("sync.never-connected", (await Assert.ThrowsAsync<RefusedException>(pair.ReadUnsentAsync)).Code);
        await using var empty = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("settings.missing", await empty.RefusalAsync(new RecoverRecords(new UnsentRecords([], [], 0))));
    }

    /// <summary>Nothing else was worth telling.</summary>
    private static void CheckAdded(int documents, RecoveredRecords added)
    {
        Assert.Empty(added.TwiceNumbered);
        Assert.Equal((documents, 0, 0, 0), (added.Documents, added.MovedDocuments, added.LostClosings, added.KeptOrders));
    }

    private static Task<Guid> SellAsync(TestSite site, ReplacedPair pair) => SellAsync(site, pair.Old);

    private static async Task<Guid> SellAsync(TestSite site, Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await site.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    private static async Task CloseAsync(TestSite site)
    {
        var open = await site.AskAsync(new ReadOpenDay());
        await site.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 0))]));
    }

    private static OrderDraft Order(Till till, Guid id, decimal quantity) =>
        new(id, "counter", [Till.Line(till.Large, quantity)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []);

    private static async Task<Guid> PlaceAsync(TestSite site, Till till, Guid id)
    {
        await site.SendAsync(new PlaceOrder(Order(till, id, 1)));
        return id;
    }

    private static Task<int> ChangeAsync(TestSite site, Till till, Guid id, decimal quantity) => site.SendAsync(new ChangeOrder(Order(till, id, quantity), 1));

    private static async Task<Guid> PayAsync(TestSite site, Guid id)
    {
        var lines = (await site.AskAsync(new ListOpenOrders())).Single(o => o.Content.OrderId == id).Content.Lines;
        var price = await site.AskAsync(new PriceSale(lines, 0));
        var sale = new SaleDraft(Guid.NewGuid(), id, lines, 0, [Till.Pay(PaymentMethod.Cash, price.Cash.Total)]);
        await site.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    private static async Task ReturnAsync(TestSite site, Guid sale)
    {
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, TestContext.Current.CancellationToken);
        var document = (await transaction.Documents.FindAsync(sale, TestContext.Current.CancellationToken))!;
        await transaction.DisposeAsync();
        ReturnLine[] lines = [new(document.Lines[0].LineId, 1, false)];
        var price = await site.AskAsync(new PriceReturn(sale, lines));
        await site.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), sale, lines, [Till.Pay(PaymentMethod.Cash, price.Total)], "Burnt")));
    }

    private static async Task AnswerAsync(TestSite site, Guid sale, string number)
    {
        await site.SendAsync(new StartTaxRequest(sale, "100001", "{}"));
        await site.SendAsync(new RecordTaxResult(sale, new TaxResult(TaxStatus.Issued, number, null, null), "{}"));
    }

    private static async Task<(TaxStatus, string?)> ResultAsync(TestSite site, Guid sale)
    {
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, TestContext.Current.CancellationToken);
        var result = (await transaction.Documents.FindTaxResultAsync(sale, TestContext.Current.CancellationToken))!;
        return (result.Status, result.TaxNumber);
    }

    private static async Task<List<string>> ReadReportAsync(TestSite site, string report, DateOnly date) =>
        [.. (await site.AskAsync(new RunReport(report, [site.Site], date, date))).Rows.Select(r => $"{report}: {string.Join('|', r)}")];
}
