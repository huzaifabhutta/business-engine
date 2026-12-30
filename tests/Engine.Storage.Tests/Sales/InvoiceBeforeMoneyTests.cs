using System.Globalization;
using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Taxes;

namespace Engine.Storage.Tests.Sales;

/// <summary>One large one for 1,800: 2,088 in cash and 1,944 by card.</summary>
public sealed class InvoiceBeforeMoneyTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task The_invoice_comes_first_and_the_money_counts_when_it_is_received(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (order, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);

        // The order is still there with all its lines, and names its invoice.
        var open = Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal((order.Lines[0].LineId, invoice.SaleId, 2_088m), (open.Content.Lines[0].LineId, open.Invoice!.SaleId, open.Invoice.Due));
        Assert.Equal((0m, 0), (await CashAsync(till), (await ReportAsync(till, "Payments")).Count));
        var receipt = await till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper));
        Assert.Equal((2_088m, 2_088m), (receipt.Total, receipt.Due));

        var paid = await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid()));
        Assert.Equal((invoice.SaleId, invoice.InvoiceNumber), (paid.SaleId, paid.InvoiceNumber));
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal(2_088m, await CashAsync(till));
        Assert.Equal(["PaymentMethod.Cash|2088|0|2088"], await ReportAsync(till, "Payments"));
        Assert.Null((await till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper))).Due);
        Assert.Equal("invoice.settled", await till.RefusalAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid())));
    }

    [Theory]
    [OnEachDatabase]
    public async Task While_an_invoice_waits_its_order_stays_as_it_says(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (order, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);
        var other = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(other));

        Assert.Equal("order.invoiced", await till.RefusalAsync(new ChangeOrder(order with { Lines = [.. order.Lines, Till.Line(till.Small, 1)] }, 2)));
        Assert.Equal("order.invoiced", await till.RefusalAsync(new JoinOrders(order.OrderId, 2, other.OrderId, 1)));
        Assert.Equal("order.invoiced", await till.RefusalAsync(new JoinOrders(other.OrderId, 1, order.OrderId, 2)));
        Assert.Equal("order.invoiced", await till.RefusalAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Left")));
        Assert.Equal("order.invoiced", await till.RefusalAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088)))));
        Assert.Equal("order.invoiced", await till.RefusalAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088)))));
        ReturnLine[] lines = [new(order.Lines[0].LineId, 1, false)];
        Assert.Equal("return.not-paid", await till.RefusalAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), invoice.SaleId, lines, [Till.Pay(PaymentMethod.Cash, 2_088)], "Cold"))));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Another_way_of_paying_replaces_the_invoice_with_the_right_tax_in_one_step(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (order, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);
        var price = await till.Site.AskAsync(new PriceInvoice(invoice.SaleId));
        Assert.Equal((2_088m, 1_944m), (price.Cash.Total, price.Digital.Total));

        // A wrong amount changes nothing at all.
        var replacement = Guid.NewGuid();
        Assert.Equal("document.not-paid", await till.RefusalAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Card, 2_088)], replacement)));
        Assert.Single(await till.Site.AskAsync(new ListSales(null)));

        var paid = await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Card, 1_944)], replacement));
        Assert.Equal((replacement, 144m, 1_944m), (paid.SaleId, paid.Tax, paid.Total));
        var documents = (await till.Site.AskAsync(new ListSales(null))).OrderBy(d => d.InvoiceNumber).ToList();
        Assert.Equal(
            [(DocumentKind.Sale, 2_088m, InvoiceState.Cancelled), (DocumentKind.CreditNote, 2_088m, InvoiceState.Cancelled), (DocumentKind.Sale, 1_944m, (InvoiceState?)null)],
            documents.Select(d => (d.Kind, d.Total, d.State)));
        Assert.Equal(invoice.SaleId, documents[1].OriginalDocumentId);
        Assert.Equal(0m, await CashAsync(till));
        Assert.Equal(["PaymentMethod.Card|1944|0|1944"], await ReportAsync(till, "Payments"));
        Assert.Equal(["Ayesha|InvoiceCancelled|1|2088|"], await ReportAsync(till, "Exceptions"));
        Assert.Equal(1m, (await till.Site.AskAsync(new RunReport("SalesByHour", [till.Site.Site], Today, Today))).Rows.Sum(r => (decimal)r[2]!));
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal(order.OrderId, (await till.DocumentAsync(replacement))!.OrderId);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_way_of_paying_with_the_same_tax_keeps_the_invoice(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (_, invoice) = await IssueAsync(till, PaymentMethod.Card, 1_944);
        var paid = await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Raast, 1_944)], Guid.NewGuid()));
        Assert.Equal(invoice.SaleId, paid.SaleId);
        Assert.Equal(["PaymentMethod.Raast|1944|0|1944"], await ReportAsync(till, "Payments"));
        Assert.Equal(PaymentMethod.Raast, Assert.Single((await till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper))).Payments).Method);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_invoice_without_its_tax_number_can_be_replaced_too(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var (_, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);
        var paid = await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Card, 1_944)], Guid.NewGuid()));

        var note = (await till.Site.AskAsync(new ListSales(null))).Single(d => d.Kind == DocumentKind.CreditNote);
        foreach (var id in new[] { invoice.SaleId, note.DocumentId, paid.SaleId }) Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, id)).Status);
        var waiting = await till.ReadAsync(t => t.Tax.ReadNextAsync(true, CancellationToken.None));
        Assert.Equal(invoice.SaleId, Assert.Single(waiting).DocumentId);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_cancelled_invoice_gives_its_order_back_and_an_owner_sees_it(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (order, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);
        Assert.Equal("invoice.reason-missing", await till.RefusalAsync(new CancelInvoice(invoice.SaleId, " ")));
        await till.SendAsync(new CancelInvoice(invoice.SaleId, "They want tea"));
        Assert.Equal("invoice.settled", await till.RefusalAsync(new CancelInvoice(invoice.SaleId, "Again")));

        var open = Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Null(open.Invoice);
        var more = order with { Lines = [.. order.Lines, Till.Line(till.Small, 2)] };
        await till.SendAsync(new ChangeOrder(more, open.Version));

        // The next invoice is a new document, also for the lines that were on the first one.
        var next = await till.SendAsync(new IssueInvoice(OrderTests.Sale(more, Till.Pay(PaymentMethod.Cash, 2_204))));
        await till.SendAsync(new ReceiveInvoicePayment(next.SaleId, [Till.Pay(PaymentMethod.Cash, 2_204)], Guid.NewGuid()));
        Assert.Equal(2_204m, await CashAsync(till));
        Assert.Equal(["Ayesha|InvoiceCancelled|1|2088|"], await ReportAsync(till, "Exceptions"));
        var totals = await till.Site.AskAsync(new RunReport("SalesSummary", [till.Site.Site], Today, Today));
        Assert.Equal(2_204m, totals.Rows.Single()[^1]);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_advance_payment_counts_once_whatever_happens_to_the_invoice(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var advance = Till.Pay(PaymentMethod.Cash, 500);
        var order = OrderTests.Draft(till) with { Advances = [advance] };
        await till.SendAsync(new PlaceOrder(order));
        var first = await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, advance, Till.Pay(PaymentMethod.Cash, 1_588))));
        Assert.Equal(1_588m, Assert.Single(await till.Site.AskAsync(new ListOpenOrders())).Invoice!.Due);
        Assert.Equal(["PaymentMethod.Cash|500|0|500"], await ReportAsync(till, "Payments"));

        await till.SendAsync(new CancelInvoice(first.SaleId, "Wrong table"));
        Assert.Equal(["PaymentMethod.Cash|500|-500|0"], await ReportAsync(till, "Payments"));
        var second = await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, advance, Till.Pay(PaymentMethod.Cash, 1_588))));
        await till.SendAsync(new ReceiveInvoicePayment(second.SaleId, [advance, Till.Pay(PaymentMethod.Cash, 1_588)], Guid.NewGuid()));
        Assert.Equal(2_088m, await CashAsync(till));
        Assert.Equal(["PaymentMethod.Cash|2588|-500|2088"], await ReportAsync(till, "Payments"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Closing_the_day_names_every_invoice_that_nobody_paid(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        var (_, invoice) = await IssueAsync(till, PaymentMethod.Cash, 2_088);

        var day = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal((invoice.InvoiceNumber, 2_088m), (Assert.Single(day.DueInvoices).InvoiceNumber, day.DueInvoices[0].Amount));
        var closing = await till.SendAsync(new CloseDay(day.BusinessDate, [new(till.Site.Device, 2_204)]));
        Assert.Equal((0m, invoice.InvoiceNumber), (closing.Holders.Single().Difference, Assert.Single(closing.DueInvoices).InvoiceNumber));

        // The money comes a day later and counts there. The closed day keeps its list and its figures.
        await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid()));
        Assert.Equal(invoice.SaleId, Assert.Single((await till.Site.AskAsync(new ReadClosing(day.BusinessDate))).DueInvoices).SaleId);
        Assert.Equal(["PaymentMethod.Cash|2204|0|2204"], await ReportAsync(till, "Payments"));
        Assert.Equal(["PaymentMethod.Cash|2088|0|2088"], await ReportAsync(till, "Payments", Today.AddDays(1)));
        var next = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal((Today.AddDays(1), 0), (next.BusinessDate, next.DueInvoices.Count));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_invoice_before_the_money_needs_an_order_and_something_to_pay_now(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal("invoice.order-missing", await till.RefusalAsync(new IssueInvoice(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        Assert.Equal("invoice.on-credit", await till.RefusalAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(PaymentMethod.CustomerCredit, 2_088)))));
        Assert.Equal("invoice.nothing-due", await till.RefusalAsync(new IssueInvoice(OrderTests.Sale(order))));
        Assert.Equal("invoice.unknown", await till.RefusalAsync(new ReceiveInvoicePayment(Guid.NewGuid(), [Till.Pay(PaymentMethod.Cash, 1)], Guid.NewGuid())));

        // A sale that was paid at once is no open invoice.
        var sale = await TaxedTill.SellAsync(till);
        Assert.Equal("invoice.unknown", await till.RefusalAsync(new CancelInvoice(sale.SaleId, "Mistake")));
    }

    private static async Task<(OrderDraft Order, CompletedSale Invoice)> IssueAsync(Till till, PaymentMethod method, decimal total)
    {
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        return (order, await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(method, total)))));
    }

    private static async Task<decimal> CashAsync(Till till) =>
        (await till.ReadAsync(t => t.Cash.ReadAsync(Today, CancellationToken.None))).Sum(e => e.Amount.Amount);

    private static async Task<List<string>> ReportAsync(Till till, string name, DateOnly? day = null) =>
        [.. (await till.Site.AskAsync(new RunReport(name, [till.Site.Site], day ?? Today, day ?? Today))).Rows.Select(r => string.Join('|', r.Select(v => v is decimal d ? d.ToString("0.##", CultureInfo.InvariantCulture) : v)))];
}
