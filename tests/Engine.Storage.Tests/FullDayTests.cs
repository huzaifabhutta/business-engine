using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Runtime.Audit;
using Engine.Runtime.Documents;
using Engine.Runtime.Reports;
using Engine.Runtime.Tests.Reports;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests;

public sealed class FullDayTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_full_day_ends_with_the_right_cash_and_reports_that_agree(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var drawer = till.Site.Device;
        var documents = new List<Guid>();
        await till.SendAsync(new MoveCash(drawer, CashMoveKind.OpeningFloat, 5_000, null));

        // One sale with every way of paying: 2,204 with the cash rate, and 2,052 with the digital rate.
        SaleDraft? cashSale = null;
        foreach (var method in Enum.GetValues<PaymentMethod>())
        {
            var isDigital = method is PaymentMethod.Card or PaymentMethod.Raast or PaymentMethod.Wallet;
            var sale = till.Example(Till.Pay(method, isDigital ? 2_052 : 2_204));
            await till.SendAsync(new CompleteSale(sale));
            await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
            documents.Add(sale.SaleId);
            if (method == PaymentMethod.Cash) cashSale = sale;
            till.Site.Time.Now += TimeSpan.FromMinutes(20);
        }

        // An order with 500 in advance and the other 1,588 when it is paid.
        var order = OrderTests.Draft(till) with { Advances = [Till.Pay(PaymentMethod.Cash, 500)] };
        await till.SendAsync(new PlaceOrder(order));
        var orderSale = OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 500), Till.Pay(PaymentMethod.Cash, 1_588));
        documents.Add((await till.SendAsync(new CompleteSale(orderSale))).SaleId);

        var refund = ReturnTests.Draft(cashSale!, [new(cashSale!.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m));
        documents.Add((await till.SendAsync(new ReturnGoods(refund))).SaleId);
        await till.SendAsync(new MoveCash(drawer, CashMoveKind.PaidOut, 500, "Gas cylinder"));
        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 1_000)));

        // 5,000 + 2,204 + 500 + 1,588 - 220.40 - 500 + 1,000
        var closing = await till.SendAsync(new CloseDay(Today, [new(drawer, 9_570)]));
        Assert.Equal(new HolderClosing(drawer, 9_571.60m, 9_570, -1.60m), Assert.Single(closing.Holders));

        // 4 x 2,204 + 3 x 2,052 + 2,088 - 220.40
        Assert.All(await ReportTotalsAsync(till, documents), total => Assert.Equal(16_839.60m, total));
        Assert.Equal(1_204, (await till.BalanceAsync()).Amount);
        Assert.Null(await till.ReadAsync(t => AuditChecker.CheckAsync(t.Audit, CancellationToken.None)));
        Assert.Empty(till.Site.Notices.Received);
    }

    private static async Task<decimal[]> ReportTotalsAsync(Till till, List<Guid> ids)
    {
        var documents = new List<FinishedDocument>();
        foreach (var id in ids) documents.Add((await till.DocumentAsync(id))!);

        var request = new ReportRequest(till.Site.Business, [till.Site.Site], Today, Today);
        IReport[] reports = [new SalesSummaryReport(), new SalesByItemReport(), new PaymentsReport(), new TaxReport()];
        return await Task.WhenAll(reports.Select(async report =>
        {
            var table = await report.RunAsync(request, new ListReader(documents), CancellationToken.None);
            var stored = await till.Site.AskAsync(new RunReport(report.Name, request.SiteIds, Today, Today));
            Assert.Equal(table.Rows.SelectMany(r => r), stored.Rows.SelectMany(r => r));
            var column = table.Columns.ToList().FindIndex(c => c.Name == "Total");
            return table.Rows.Sum(r => (decimal)r[column]!);
        }));
    }
}
