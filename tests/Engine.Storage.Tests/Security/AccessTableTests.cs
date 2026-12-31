using System.Data.Common;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Taxes;

namespace Engine.Storage.Tests.Security;

/// <summary>The table in section 11 of the specification, row by row. The answers are for technician, preparer, assistant, operator, manager and owner.</summary>
public sealed class AccessTableTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public async Task An_assistant_takes_and_changes_orders_but_no_money_in_advance()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("no no yes yes yes yes", await TryAsAllAsync(till, async () =>
        {
            var order = OrderTests.Draft(till);
            await till.SendAsync(new PlaceOrder(order));
            await till.SendAsync(new ChangeOrder(order with { Lines = [.. order.Lines, Till.Line(till.Large, 2)] }, 1));
        }));
        Assert.Equal("no no no yes yes yes", await TryAsAllAsync(till, () => till.SendAsync(new PlaceOrder(OrderTests.Draft(till) with { Advances = [Till.Pay(PaymentMethod.Cash, 500)] }))));
    }

    [Fact]
    public async Task Everyone_who_handles_money_sells_takes_payment_and_counts_cash()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var day = Today;
        Assert.Equal("no no no yes yes yes", await TryAsAllAsync(till, async () =>
        {
            await SellAsync(till);
            await till.SendAsync(new CloseDay(day, [new(till.Site.Device, 2_204)]));
            day = day.AddDays(1);
            till.Site.Time.Now += TimeSpan.FromDays(1);
        }));
    }

    [Theory]
    [InlineData(200, 0, 0, 2_088, "yes")]
    [InlineData(200.01, 0, 0, 2_087.99, "no")]
    [InlineData(0, 201, 0, 2_086.84, "no")]
    [InlineData(0, 0, 201, 2_086.84, "no")]
    [InlineData(70, 70, 70, 2_076.40, "no")]
    public async Task Operators_give_at_most_ten_percent_off_in_any_way(
        decimal offBill, decimal offLine, decimal offPrice, decimal total, string operatorMay)
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal($"no no no {operatorMay} yes yes", await TryAsAllAsync(till, () =>
        {
            var large = Till.Line(till.Large, 1);
            large = large with { UnitPrice = large.UnitPrice - offPrice, Discount = offLine };
            var sale = till.Example(Till.Pay(PaymentMethod.Cash, total)) with { Lines = [large, Till.Line(till.Small, 4)], BillDiscount = offBill };
            return till.SendAsync(new CompleteSale(sale));
        }));
    }

    [Fact]
    public async Task Everyone_cancels_an_invoice_that_nobody_paid_and_it_is_recorded()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("no no no yes yes yes", await TryAsAllAsync(till, async () =>
        {
            var order = OrderTests.Draft(till);
            await till.SendAsync(new PlaceOrder(order));
            var invoice = await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
            await till.SendAsync(new CancelInvoice(invoice.SaleId, "Wrong"));
        }));
        Assert.Equal(3, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM exception_entries WHERE kind = 'InvoiceCancelled' AND reason = 'Wrong'"));
    }

    [Fact]
    public async Task Operators_cannot_take_goods_back()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("no no no no yes yes", await TryAsAllAsync(till, async () =>
        {
            var sale = await SellAsync(till);
            await till.SendAsync(new ReturnGoods(
                ReturnTests.Draft(sale, [new(sale.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m))));
        }));
    }

    [Theory]
    [InlineData(false, "yes")]
    [InlineData(true, "no")]
    public async Task Operators_cancel_an_order_only_before_it_is_ready(bool isReady, string operatorMay)
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal($"no no {operatorMay} {operatorMay} yes yes", await TryAsAllAsync(till, async () =>
        {
            var order = OrderTests.Draft(till);
            await till.SendAsync(new PlaceOrder(order));
            if (isReady) await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Ready, null, null));
            await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Customer left"));
        }));
    }

    [Theory]
    [InlineData(0, "yes")]
    [InlineData(1, "no")]
    public async Task Everyone_reprints_todays_receipts_but_operators_no_older_ones_and_it_is_recorded(int daysLater, string operatorMay)
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await SellAsync(till);
        till.Site.Time.Now += TimeSpan.FromDays(daysLater);

        Assert.Equal($"no no no {operatorMay} yes yes", await TryAsAllAsync(till, () => till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper))));
        Assert.Equal(
            operatorMay == "yes" ? 3 : 2, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries WHERE action = 'receipt.issued'"));
    }

    [Fact]
    public async Task Everyone_opens_the_drawer_and_it_is_recorded()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("no no no yes yes yes", await TryAsAllAsync(till, () => till.SendAsync(new OpenDrawer("Change"))));
        Assert.Equal(3, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries WHERE action = 'drawer.opened'"));
    }

    [Fact]
    public async Task Operators_see_no_reports_managers_their_site_and_owners_all()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("no no no no yes yes", await TryAsAllAsync(till, () => ReportAsync(till, till.Site.Site)));

        var second = Guid.NewGuid();
        await till.Site.Engine.ExecuteAsync(
            new SetUpSite(Sample.Settings(till.Site.Staff) with { SiteName = "Second" }, TestSite.OwnerPin, "Counter", till.Site.DeviceKey, "1"),
            till.Site.Context() with { SiteId = second }, TestContext.Current.CancellationToken);
        Assert.Equal("no no no no no yes", await TryAsAllAsync(till, () => ReportAsync(till, till.Site.Site, second)));

        // Otherwise it would look like a site without sales.
        till.Site.Role = StaffRole.Owner;
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => ReportAsync(till, till.Site.Site, Guid.NewGuid()));
        Assert.Equal("report.site-unknown", refusal.Code);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Operators_see_only_the_closing_of_their_own_station(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (counter, second) = (till.Site.Device, Guid.NewGuid());
        await SellAsync(till);
        till.Site.Device = second;
        await till.SendAsync(new RequestDevice("Second counter", till.Site.DeviceKey));
        till.Site.Device = counter;
        await till.SendAsync(new ApproveDevice(second, "2"));
        till.Site.Device = second;
        await SellAsync(till);
        await till.SendAsync(new CloseDay(Today, [new(counter, 2_200), new(second, 2_204)]));

        async Task<Guid[]> SeenByAsync(StaffRole role)
        {
            till.Site.Role = role;
            return [.. (await till.Site.AskAsync(new ReadClosing(Today))).Holders.Select(h => h.HolderId)];
        }

        Assert.Equal([second], await SeenByAsync(StaffRole.Operator));
        Assert.Equal(2, (await SeenByAsync(StaffRole.Manager)).Length);
        Assert.Equal(2, (await SeenByAsync(StaffRole.Owner)).Length);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(new ReadClosing(Today.AddDays(1))));
        Assert.Equal("closing.unknown", refusal.Code);
    }

    [Fact]
    public async Task Operators_do_not_decide_about_invoices_without_a_tax_number()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var number = 0;
        Assert.Equal("no no no no yes yes", await TryAsAllAsync(till, () => till.Site.AskAsync(new ReadTaxBacklog())));
        foreach (var decide in new Func<Guid, Task>[] { s => till.SendAsync(new SendInvoiceAgain(s)), s => till.SendAsync(new EnterTaxNumber(s, $"T-{++number}")) })
        {
            Assert.Equal("no no no no yes yes", await TryAsAllAsync(till, async () =>
            {
                var sale = await SellAsync(till);
                await TaxedTill.SetAsync(till, sale.SaleId, new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer));
                await decide(sale.SaleId);
            }));
        }
    }

    [Fact]
    public async Task Only_owners_change_prices_staff_and_settings()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        const string OnlyOwners = "no no no no no yes";
        var another = Guid.NewGuid();
        var settings = Sample.Settings(till.Site.Staff);
        settings = settings with { Staff = [.. settings.Staff, new StaffMember(another, "Usman", StaffRole.Operator)] };

        Assert.Equal(OnlyOwners, await TryAsAllAsync(till, () => till.SendAsync(new SaveItem(till.Large with { Name = "Extra large" }))));
        Assert.Equal(OnlyOwners, await TryAsAllAsync(till, () => till.SendAsync(new ApplySettings(settings))));
        Assert.Equal(OnlyOwners, await TryAsAllAsync(till, () => till.SendAsync(new SetPin(another, new SecretText("7391")))));
    }

    [Fact]
    public async Task Everyone_except_an_operator_connects_the_tax_authority_but_only_owners_go_live()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var (numbers, codes) = (Sample.Submission.Registrations, Sample.Submission.Classifications);
        Assert.Equal("yes no no no yes yes", await TryAsAllAsync(till, () => till.SendAsync(new SaveTaxConnection(numbers, codes))));

        // The owner is refused for another reason, because the rates are not confirmed here.
        Assert.Equal("tax.rate-unconfirmed", (await Assert.ThrowsAsync<CommandRefusedException>(() => TryAsAllAsync(till, () => till.SendAsync(new GoLive(numbers))))).Code);
        Assert.Equal(StaffRole.Owner, till.Site.Role);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Nobody_deletes_a_sale(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await SellAsync(till);

        // Someone can leave the staff, but nothing that was sold can be removed.
        Assert.Equal(
            ["RemoveStaffMember"],
            typeof(IEngine).Assembly.GetTypes().Select(t => t.Name)
                .Where(n => n.StartsWith("Delete", StringComparison.Ordinal) || n.StartsWith("Remove", StringComparison.Ordinal)));
        foreach (var table in new[] { "documents", "document_lines", "document_payments" })
            await Assert.ThrowsAnyAsync<DbException>(() => till.Site.Raw.ExecuteAsync($"DELETE FROM {table}", till.Site.Business));
    }

    /// <summary>Tries the same as each role, from the technician to the owner. Only a missing permission counts as a no.</summary>
    private static async Task<string> TryAsAllAsync(Till till, Func<Task> work)
    {
        till.Site.Role = StaffRole.Owner;
        await till.SendAsync(new SaveStaffMember(till.Site.Staff[StaffRole.Technician], "Bilal", StaffRole.Technician));
        await till.SendAsync(new SaveStaffMember(till.Site.Staff[StaffRole.Preparer], "Nasir", StaffRole.Preparer));
        await till.SendAsync(new SaveStaffMember(till.Site.Staff[StaffRole.Assistant], "Adeel", StaffRole.Assistant));
        var answers = new List<string>();
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            till.Site.Role = role;
            try
            {
                await work();
                answers.Add("yes");
            }
            catch (CommandRefusedException refusal) when (refusal.Code == "permission.missing")
            {
                answers.Add("no");
            }
        }

        return string.Join(' ', answers);
    }

    private static async Task<SaleDraft> SellAsync(Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return sale;
    }

    private static Task<ReportTable> ReportAsync(Till till, params Guid[] sites) => till.Site.AskAsync(new RunReport("SalesSummary", sites, Today, Today));
}
