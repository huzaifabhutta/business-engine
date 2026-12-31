using Engine.Contracts.Approvals;
using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Health;
using Engine.Runtime.Approvals;
using Engine.Runtime.Items;
using Engine.Runtime.Items.Presentation;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Sync;

/// <summary>A short business day with a bit of everything, so that no kind of record is forgotten.</summary>
internal static class MixedWork
{
    public static readonly string[] Reports =
        ["SalesSummary", "SalesByItem", "SalesByHour", "Payments", "Tax", "DailyClosing", "Exceptions", "Stock", "restaurant.sales-by-dish"];

    /// <summary>These only have something where guests dined.</summary>
    public static readonly string[] KitchenReports = ["restaurant.kitchen-times", "restaurant.cancelled-by-waiter"];

    /// <summary>Works, and closes the day.</summary>
    public static async Task DoAsync(Till till)
    {
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));
        if ((await till.ReadAsync(t => t.Settings.FindLatestAsync(CancellationToken.None)))!.Submission is { } submission)
            await till.SendAsync(new SaveTaxConnection(submission.Registrations, submission.Classifications));
        await till.SendAsync(new PlaceOrder(new OrderDraft(
            Guid.NewGuid(), "counter", [Till.Line(till.Large, 1)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [])));
        await till.SendAsync(new ChangeAvailability(till.Small.ItemId, null, Availability.SoldOutToday));
        var onCredit = till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204));
        await till.SendAsync(new CompleteSale(onCredit));
        await till.SendAsync(new MoveCash(till.Site.User, CashMoveKind.PaidIn, 100, "Change for the way"));
        await till.SendAsync(new ReceiveCash(till.Site.User, 100, 100));

        // If the site is connected to a tax authority, this sale gets its number and the next ones wait.
        await till.SendAsync(new StartTaxRequest(onCredit.SaleId, "100001", "{}"));
        await till.SendAsync(new RecordTaxResult(onCredit.SaleId, new TaxResult(TaxStatus.Issued, "9000001", "https://example.com/9000001", null), "{}"));

        await till.SendAsync(new IssueReceipt(onCredit.SaleId, ReceiptMedium.Paper));
        await till.SendAsync(new IssueReceipt(onCredit.SaleId, ReceiptMedium.Paper));
        var payment = Guid.NewGuid();
        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, new Payment(PaymentMethod.Raast, 204, "R-1")) { PaymentId = payment });
        await till.SendAsync(new IssuePaymentSlip(payment, ReceiptMedium.Paper));
        ReturnLine[] lines = [new(onCredit.Lines[1].LineId, 1, true)];
        var price = await till.Site.AskAsync(new PriceReturn(onCredit.SaleId, lines));
        await till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), onCredit.SaleId, lines, [Till.Pay(PaymentMethod.Cash, price.Total)], "Burnt")));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, (await till.Site.AskAsync(new PriceSale(till.Example().Lines, 100))).Digital.Total))));
        var open = await till.Site.AskAsync(new ReadOpenDay());
        await till.Site.NoteComputerAsync(new ComputerCondition("1.0.0", 9_000_000_000, till.Site.Time.Now, null, 1));
        await till.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 6_900))]));

        // Only a site that has reached the cloud can ask, so this one is written directly. Nobody answered in time.
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        var now = till.Site.Time.Now;
        var question = new OwnerQuestion(Guid.NewGuid(), Guid.NewGuid(), 500, "Regular customer", "Counter", "Sana", now, now + AskOwnersHandler.Longest, OwnerQuestionState.Ended);
        await transaction.Questions.SaveAsync(new KeptQuestion(question, till.Site.User, null), CancellationToken.None);
        await transaction.CommitAsync();
    }

    /// <summary>Guests at a table, from the menu to the bill, so that a restaurant has something in each of its tables.</summary>
    public static async Task DineAsync(Till till)
    {
        var (area, group, item) = (new Area(Guid.NewGuid(), "Hall", 1, true), new MenuGroup(Guid.NewGuid(), "Main", 1, true), Sample.Item("K", "Chicken Karahi", 950));
        var (table, half) = (new Table(Guid.NewGuid(), area.AreaId, "1", 4, true), new DishSize(Guid.NewGuid(), "Half", 950));
        var butter = new Extra(Guid.NewGuid(), "Butter", 50, true, [group.GroupId]);
        await till.SendAsync(new SaveArea(area));
        await till.SendAsync(new SaveTable(table));
        await till.SendAsync(new ArrangeArea(
            area.AreaId, [table with { Place = new TablePlace(60, 90, TableShape.Round, false) }],
            [new RoomPart(Guid.NewGuid(), area.AreaId, RoomPartKind.Kitchen, 826, 18, 110, 190)], []));
        await till.SendAsync(new SaveMenuGroup(group));
        await till.SendAsync(new SaveItem(item));
        await till.SendAsync(new DescribeItem(item.ItemId, "Cooked for you"));
        await till.SendAsync(new SaveDish(new Dish(item.ItemId, group.GroupId, 1, true, [half])));
        await till.SendAsync(new SaveCosts(item.ItemId, [new SizeCost(half.SizeId, 410.50m)]));
        await till.SendAsync(new SaveExtra(butter));
        await till.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Kitchen", 1, true, true, true, [group.GroupId])));

        var line = Till.Line(item, 2) with
        {
            VariantId = half.SizeId,
            UnitPrice = 1_000,
            Attributes = new Dictionary<string, string> { ["extras"] = $"{butter.ExtraId}", ["note"] = "کم مرچ" },
        };
        OrderDraft Order() => new(
            Guid.NewGuid(), "dine-in", [line with { LineId = Guid.NewGuid() }], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
            new Dictionary<string, string> { ["table"] = $"{table.TableId}", ["waiter"] = $"{till.Site.User}" });
        var (paid, open) = (Order(), Order());
        await till.SendAsync(new PlaceOrder(paid));
        await till.SendAsync(new FinishKitchenTicket(1, true));
        await till.SendAsync(new ServeTickets([1], true));
        await till.SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), paid.OrderId, paid.Lines, 0, [Till.Pay(PaymentMethod.Cash, 2_320)])));
        await till.SendAsync(new PlaceOrder(open));
    }

    /// <summary>Another order like the open one of <see cref="DineAsync"/>, whose invoice comes before the money.</summary>
    public static async Task InvoiceAsync(Till till)
    {
        var open = (await till.Site.AskAsync(new ListOpenOrders())).Single().Content;
        var order = open with { OrderId = Guid.NewGuid(), Lines = [open.Lines[0] with { LineId = Guid.NewGuid() }] };
        await till.SendAsync(new PlaceOrder(order));
        var price = await till.Site.AskAsync(new PriceSale(order.Lines, 0));
        var invoice = new SaleDraft(Guid.NewGuid(), order.OrderId, order.Lines, 0, [Till.Pay(PaymentMethod.Card, price.Digital.Total)]);
        await till.SendAsync(new IssueInvoice(invoice));
        await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Raast, price.Digital.Total)], Guid.NewGuid()));
    }

    /// <summary>Asks for every report at the site and in the cloud.</summary>
    public static async Task CheckReportsAsync(SyncPair pair, DateOnly from, DateOnly to)
    {
        foreach (var report in Reports.Concat(KitchenReports))
        {
            var ask = new RunReport(report, [pair.Till.Site.Site], from, to);
            var (here, there) = (await pair.Till.Site.AskAsync(ask), await pair.AskCloudAsync(ask));
            if (!KitchenReports.Contains(report)) Assert.NotEmpty(here.Rows);
            Assert.Equal(here.Rows.Select(r => string.Join('|', r)), there.Rows.Select(r => string.Join('|', r)));
        }
    }
}
