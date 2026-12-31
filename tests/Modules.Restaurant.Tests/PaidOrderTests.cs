using Engine.Contracts.Items;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

public sealed class PaidOrderTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Splitting_a_sent_order_cooks_nothing_again_and_cancels_nothing(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var (karahi, naan) = (Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain, 5));
        var order = diner.Order(diner.One, karahi, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        var before = await JobsAsync(diner);

        var (second, part) = (Guid.NewGuid(), Guid.NewGuid());
        await diner.Till.SendAsync(new SplitOrder(order.OrderId, 1, second, [new(karahi.LineId, 1, Guid.NewGuid()), new(naan.LineId, 2, part)]));
        Assert.Equal(before, await JobsAsync(diner));
        Assert.Single(await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId)));

        // Both orders know what the kitchen has, so taking it off is still protected, and one more is only one more.
        var parts = (await diner.Site.AskAsync(new ListOpenOrders())).ToDictionary(o => o.Content.OrderId);
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(Fewer(parts[second], part)));
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(Fewer(parts[second], karahi.LineId)));
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(Fewer(parts[order.OrderId], naan.LineId)));
        var more = parts[second].Content with { Lines = [.. parts[second].Content.Lines.Select(l => l.LineId == part ? l with { Quantity = 3 } : l)] };
        await diner.Till.SendAsync(new ChangeOrder(more, 1));
        var added = Assert.Single((await diner.Site.AskAsync(new ListWaitingJobs("Tandoor"))).Skip(1));
        Assert.Equal(1, added.Content.Lines.Single().Quantity);

        ChangeOrder Fewer(OrderInfo from, Guid line) => new(
            from.Content with { Lines = [.. from.Content.Lines.Select(l => l.LineId == line ? l with { Quantity = l.Quantity / 2 } : l)] }, from.Version)
        { Reason = "Wrong" };
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_receipt_shows_the_table_or_the_name_to_call_as_it_was_when_paid(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var table = await PayAsync(diner, diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)));
        var away = await PayAsync(diner, diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)) with
        {
            Channel = Channels.Takeaway,
            Attributes = new Dictionary<string, string> { [OrderAttributes.Customer] = "Ahmed" },
        });
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveTable(diner.One with { Name = "Window" }));

        Assert.Equal([new("Table", "1")], (await diner.Till.SendAsync(new IssueReceipt(table.SaleId, ReceiptMedium.Digital))).Notes);
        Assert.Equal([new("Contact", "Ahmed")], (await diner.Till.SendAsync(new IssueReceipt(away.SaleId, ReceiptMedium.Digital))).Notes);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_invoice_before_the_money_names_the_table_and_counts_for_it_once(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full));
        await diner.Till.SendAsync(new PlaceOrder(order));
        var invoice = await diner.Till.SendAsync(new IssueInvoice(new SaleDraft(Guid.NewGuid(), order.OrderId, order.Lines, 0, [Till.Pay(PaymentMethod.Cash, 2_088)])));
        Assert.Equal([new("Table", "1")], (await diner.Till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Digital))).Notes);
        Assert.Equal([new("Table", "1")], Assert.Single((await diner.Site.AskAsync(new Engine.Contracts.Cash.ReadOpenDay())).DueInvoices).Notes);
        Assert.Equal([("1", 1m, 2_088m)], await ByTableAsync());

        var paid = await diner.Till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Card, 1_944)], Guid.NewGuid()));
        Assert.Equal([new("Table", "1")], (await diner.Till.SendAsync(new IssueReceipt(paid.SaleId, ReceiptMedium.Digital))).Notes);
        Assert.Equal([("1", 1m, 1_944m)], await ByTableAsync());

        async Task<IEnumerable<(string?, decimal, decimal)>> ByTableAsync()
        {
            diner.Site.Role = StaffRole.Manager;
            var report = await diner.Site.AskAsync(new RunReport("restaurant.sales-by-table", [diner.Site.Site], Today, Today));
            diner.Site.Role = StaffRole.Operator;
            return report.Rows.Select(r => ((string?)r[1], (decimal)r[2]!, (decimal)r[5]!));
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_receipt_has_the_second_name_of_a_dish_as_it_was_when_paid_and_so_has_its_credit_note(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await NameAsync("نان");
        var paid = await PayAsync(diner, diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain), Diner.Line(diner.Karahi, diner.Full)));
        await NameAsync("سادہ نان");
        var receipt = await diner.Till.SendAsync(new IssueReceipt(paid.SaleId, ReceiptMedium.Digital));
        Assert.Equal([("Naan", "نان"), ("Chicken Karahi", null)], receipt.Lines.Select(l => (l.Name, l.SecondName)));

        diner.Site.Role = StaffRole.Manager;
        ReturnLine[] naan = [new(paid.Lines[0].LineId, 1, false)];
        var back = await diner.Site.AskAsync(new PriceReturn(paid.SaleId, naan));
        var note = new ReturnDraft(Guid.NewGuid(), paid.SaleId, naan, [Till.Pay(PaymentMethod.Cash, back.Total)], "Cold");
        await diner.Till.SendAsync(new ReturnGoods(note));
        Assert.Equal("نان", Assert.Single((await diner.Till.SendAsync(new IssueReceipt(note.ReturnId, ReceiptMedium.Digital))).Lines).SecondName);

        async Task NameAsync(string name)
        {
            var role = diner.Site.Role;
            diner.Site.Role = StaffRole.Owner;
            await diner.Till.SendAsync(new SaveItem(diner.Naan with { Attributes = new Dictionary<string, string> { [ItemAttributes.SecondName] = name } }));
            diner.Site.Role = role;
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task Reports_by_table_waiter_and_dish_agree_with_the_report_of_the_engine(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var spicy = Diner.Line(diner.Karahi, diner.Full, 1, diner.Butter) with { Name = "Karahi, Full, Butter" };
        var first = await PayAsync(diner, diner.Order(diner.One, spicy, Diner.Line(diner.Naan, diner.Plain, 4)));
        await PayAsync(diner, diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full) with { Name = "Karahi, Full" }));
        await PayAsync(diner, diner.Order(diner.Two, Diner.Line(diner.Karahi, diner.Half)));
        await PayAsync(diner, null);
        diner.Site.Role = StaffRole.Manager;
        ReturnLine[] naan = [new(first.Lines[1].LineId, 1, false)];
        var back = await diner.Site.AskAsync(new PriceReturn(first.SaleId, naan));
        await diner.Till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), first.SaleId, naan, [Till.Pay(PaymentMethod.Cash, back.Total)], "Cold")));

        var waiter = diner.Site.Staff[StaffRole.Operator];
        var (all, tables, waiters, dishes) = (await RunAsync("SalesSummary"), await RunAsync("restaurant.sales-by-table"),
            await RunAsync("restaurant.sales-by-waiter"), await RunAsync("restaurant.sales-by-dish"));

        // 1,920 + 160 - 40 + 1,800 at table 1, 950 at table 2, and one naan without an order. All with 16% tax.
        Assert.Equal([("dine-in", "1", 2m, 4_454.40m), ("dine-in", "2", 1m, 1_102.00m), (null, null, 1m, 46.40m)],
            tables.Rows.Select(r => ((string?)r[0], (string?)r[1], (decimal)r[2]!, (decimal)r[5]!)));
        Assert.Equal([(waiter, 3m, 5_556.40m), (null, 1m, 46.40m)], waiters.Rows.Select(r => ((Guid?)r[0], (decimal)r[1]!, (decimal)r[4]!)));
        Assert.Equal([("Main", "Karahi, Full", 2m, 2m, 4_315.20m), ("Main", "Chicken Karahi", 1m, 1m, 1_102.00m), ("Bread", "Naan", 2m, 4m, 185.60m)],
            dishes.Rows.Select(r => ((string)r[0]!, (string)r[1]!, (decimal)r[2]!, (decimal)r[3]!, (decimal)r[6]!)));
        Assert.Equal(ColumnKind.Person, waiters.Columns[0].Kind);

        var total = Sum(all);
        Assert.Equal((5_602.80m, total, total, total), (total, Sum(tables), Sum(waiters), Sum(dishes)));

        // The next day has only a return, and it still counts for the table.
        await diner.Till.SendAsync(new Engine.Contracts.Cash.CloseDay(Today, [new(diner.Site.Device, 0)]));
        await diner.Till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), first.SaleId, naan, [Till.Pay(PaymentMethod.Cash, back.Total)], "Cold")));
        Assert.Equal([("dine-in", "1", 0m, -46.40m)], (await RunAsync("restaurant.sales-by-table", 1)).Rows.Select(r => ((string?)r[0], (string?)r[1], (decimal)r[2]!, (decimal)r[5]!)));

        Task<ReportTable> RunAsync(string name, int days = 0) =>
            diner.Site.AskAsync(new RunReport(name, [diner.Site.Site], Today.AddDays(days), Today.AddDays(days)));
    }

    private static decimal Sum(ReportTable report)
    {
        var column = report.Columns.Select(c => c.Name).ToList().IndexOf("Total");
        return report.Rows.Sum(r => (decimal)r[column]!);
    }

    private static async Task<SaleDraft> PayAsync(Diner diner, OrderDraft? order)
    {
        if (order is not null) await diner.Till.SendAsync(new PlaceOrder(order));
        var lines = order?.Lines ?? [Diner.Line(diner.Naan, diner.Plain)];
        var price = await diner.Site.AskAsync(new PriceSale(lines, 0));
        var sale = new SaleDraft(Guid.NewGuid(), order?.OrderId, lines, 0, [Till.Pay(PaymentMethod.Cash, price.Cash.Total)]);
        await diner.Till.SendAsync(new CompleteSale(sale));
        return sale;
    }

    private static async Task<Guid[]> JobsAsync(Diner diner) => [.. (await diner.Site.AskAsync(new ListWaitingJobs(null))).Select(j => j.JobId)];
}
