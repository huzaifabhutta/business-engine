using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Sync;

/// <summary>A short business day with a bit of everything, so that no kind of record is forgotten.</summary>
internal static class MixedWork
{
    public static readonly string[] Reports =
        ["SalesSummary", "SalesByItem", "Payments", "Tax", "DailyClosing", "Exceptions", "Stock", "restaurant.sales-by-dish"];

    /// <summary>Works, and closes the day.</summary>
    public static async Task DoAsync(Till till)
    {
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));
        await till.SendAsync(new PlaceOrder(new OrderDraft(
            Guid.NewGuid(), "counter", [Till.Line(till.Large, 1)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [])));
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

    /// <summary>Asks for every report at the site and in the cloud.</summary>
    public static async Task CheckReportsAsync(SyncPair pair, DateOnly from, DateOnly to)
    {
        foreach (var report in Reports)
        {
            var ask = new RunReport(report, [pair.Till.Site.Site], from, to);
            var (here, there) = (await pair.Till.Site.AskAsync(ask), await pair.AskCloudAsync(ask));
            Assert.NotEmpty(here.Rows);
            Assert.Equal(here.Rows.Select(r => string.Join('|', r)), there.Rows.Select(r => string.Join('|', r)));
        }
    }
}
