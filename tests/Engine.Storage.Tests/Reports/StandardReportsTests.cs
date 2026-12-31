using System.Globalization;
using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Stock;
using Engine.Contracts.Tax;
using Engine.Runtime.Reports;
using Engine.Storage.Tests.Modules;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Reports;

public sealed class StandardReportsTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    /// <summary>Calculated by hand from the day in <see cref="FillDayAsync"/>. The same figures must come from both databases.</summary>
    private static readonly Dictionary<string, string[]> Expected = new()
    {
        ["DailyClosing"] = ["2026-12-28|SITE|Counter|5000|4292|0|0|0|0|9292|9290|-2"],
        ["SalesSummary"] = ["2026-12-28|SITE|2|4292|0|200|3700|592|4292"],
        ["SalesByItem"] = ["Large|2|2|179.47|3320.53|531.28|3851.81", "Small|2|8|20.53|379.47|60.72|440.19"],
        ["SalesByHour"] = ["Monday|15:00|2|3700|4292"],
        ["Payments"] = ["PaymentMethod.Cash|4292|0|4292"],
        ["Tax"] = ["16|3700|592|4292|0"],
        ["Exceptions"] =
        [
            "Hamza|Discount|1|100|", "Hamza|LowerPrice|1|100|", "Hamza|DuplicateReceipt|2|0|", "Sana|Discount|1|100|", "Sana|Cancellation|1|1800|",
        ],
        ["Stock"] = ["SITE|Large|||main|piece|0|0|2|-2", "SITE|Small|||main|piece|0|100|8|92"],
    };

    [Theory]
    [OnEachDatabase]
    public async Task Each_report_shows_the_figures_calculated_by_hand(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await FillDayAsync(till);
        Assert.Equal(Expected.Keys.Order(), StandardReports.All.Select(r => r.Name).Order());
        foreach (var (name, rows) in Expected) Assert.Equal(rows, await RunAsync(till, name, Today));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_closed_day_stays_the_same_after_a_later_return_and_only_the_tax_status_moves(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = await FillDayAsync(till);
        await till.SendAsync(new ReturnGoods(
            ReturnTests.Draft(sale, [new(sale.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m))));
        await using (var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None))
        {
            await transaction.Documents.SetTaxResultAsync(sale.SaleId, new TaxResult(TaxStatus.Pending, null, null, null), CancellationToken.None);
            await transaction.CommitAsync();
        }

        foreach (var (name, rows) in Expected.Where(e => e.Key != "Tax")) Assert.Equal(rows, await RunAsync(till, name, Today));
        Assert.Equal(["16|3700|592|4292|2204"], await RunAsync(till, "Tax", Today));

        var next = Today.AddDays(1);
        Assert.Equal(["2026-12-29|SITE|Counter|0|0|220.4|0|0|0|-220.4||"], await RunAsync(till, "DailyClosing", next));
        Assert.Equal(["2026-12-29|SITE|0|0|-220.4|-10|-190|-30.4|-220.4"], await RunAsync(till, "SalesSummary", next));
        Assert.Equal(["Tuesday|15:00|0|-190|-220.4"], await RunAsync(till, "SalesByHour", next));
        Assert.Equal(["Hamza|Return|1|220.4|"], await RunAsync(till, "Exceptions", next));
        Assert.Equal(["SITE|Large|||main|piece|-2|0|0|-2", "SITE|Small|||main|piece|92|4|0|96"], await RunAsync(till, "Stock", next));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_command_that_fails_at_the_end_leaves_no_exception_and_no_event_of_it(DatabaseKind kind)
    {
        var isBroken = false;
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(FakeModule.On(
            ["sale.completed", "sale.returned", "order.moved", "receipt.issued"],
            (_, _) => isBroken ? throw new FormatException("A mistake in the module.") : Task.CompletedTask));
        var till = await Till.OpenAsync(site, "fake");
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_088)) with { Lines = [Till.Line(till.Large, 1)], BillDiscount = 0 };
        await till.SendAsync(new CompleteSale(sale));
        await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));

        isBroken = true;
        Assert.Equal("module.failed", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));
        Assert.Equal("module.failed", await till.RefusalAsync(new ReturnGoods(
            ReturnTests.Draft(sale, [new(sale.Lines[0].LineId, 1, true)], Till.Pay(PaymentMethod.Cash, 2_088)))));
        Assert.Equal("module.failed", await till.RefusalAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Customer left")));
        Assert.Equal("module.failed", await till.RefusalAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper)));

        Assert.Empty(await RunAsync(till, "Exceptions", Today));
        Assert.Equal(0, await CountEventsAsync(till));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Each_exception_has_an_event_so_that_the_cloud_learns_about_it(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await FillDayAsync(till);
        Assert.Equal(6, await CountEventsAsync(till));
        Assert.Equal(6, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM exception_entries"));
    }

    [Fact]
    public async Task Cash_that_was_handed_over_leaves_one_holder_and_reaches_the_other()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var sana = till.Site.Staff[StaffRole.Operator];
        await till.SendAsync(new MoveCash(sana, CashMoveKind.PaidIn, 700, "Change for deliveries"));
        await till.SendAsync(new ReceiveCash(sana, 700, 650));
        Assert.Equal(["2026-12-28|SITE|Sana|0|0|0|700|0|-650|50||", "2026-12-28|SITE|Counter|0|0|0|0|0|650|650||"], await RunAsync(till, "DailyClosing", Today));
    }

    [Fact]
    public async Task Cash_carried_by_a_person_is_shown_with_their_name()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await till.SendAsync(new MoveCash(till.Site.Staff[StaffRole.Operator], CashMoveKind.PaidIn, 700, "Change for deliveries"));
        Assert.Equal(["2026-12-28|SITE|Sana|0|0|0|700|0|0|700||"], await RunAsync(till, "DailyClosing", Today));
    }

    /// <summary>
    /// The operator sells for 2,204 with 100 off, and cancels an order of 1,800. The manager sells the large one for 1,700 instead of 1,800
    /// with 100 off for 2,088, and prints that receipt 3 times. 9,290 is counted, which is 2 short.
    /// </summary>
    private static async Task<SaleDraft> FillDayAsync(Till till)
    {
        await till.SendAsync(new ChangeStock(till.Small.ItemId, null, null, 100, "Delivery"));
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));

        till.Site.Role = StaffRole.Operator;
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Customer left"));

        till.Site.Role = StaffRole.Manager;
        var cheaper = till.Example(Till.Pay(PaymentMethod.Cash, 2_088)) with
        {
            Lines = [Till.Line(till.Large, 1) with { UnitPrice = 1_700 }, Till.Line(till.Small, 4)],
        };
        await till.SendAsync(new CompleteSale(cheaper));
        for (var i = 0; i < 3; i++) await till.SendAsync(new IssueReceipt(cheaper.SaleId, ReceiptMedium.Paper));
        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 9_290)]));
        return sale;
    }

    private static Task<long> CountEventsAsync(Till till) => till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM events WHERE type = 'exception.noted'");

    private static async Task<string[]> RunAsync(Till till, string name, DateOnly date)
    {
        var table = await till.Site.AskAsync(new RunReport(name, [till.Site.Site], date, date));
        Assert.All(table.Rows, r => Assert.Equal(table.Columns.Count, r.Count));
        return [.. table.Rows.Select(r => string.Join('|', r.Select(ToText)).Replace(till.Site.Site.ToString(), "SITE", StringComparison.Ordinal))];
    }

    private static string ToText(object? value) => value switch
    {
        decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => $"{value}",
    };
}
