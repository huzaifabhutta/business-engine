using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;

namespace Engine.Storage.Tests.Sales;

public sealed class ApproveDiscountTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task An_operator_gives_what_a_manager_approved_and_the_report_names_both(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 1_740)) with { BillDiscount = 500 };
        Assert.Equal("permission.missing", await till.RefusalAsync(new CompleteSale(sale)));
        Assert.Equal("permission.missing", await till.RefusalAsync(new ApproveDiscount(sale.SaleId, 500, "Regular guest")));

        await ApproveAsync(till, sale.SaleId, 500, " Regular guest ");
        await till.SendAsync(new CompleteSale(sale));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

        // What nobody had to approve stands apart.
        till.Site.Role = StaffRole.Manager;
        var report = await till.Site.AskAsync(new RunReport("Exceptions", [till.Site.Site], Today, Today));
        Assert.Equal(["Sana|Discount|1|100|", "Sana|Discount|1|500|Hamza"], report.Rows.Select(r => string.Join('|', r)));
        Assert.Equal("Regular guest", await till.Site.Raw.ReadAsync<string>("SELECT reason FROM exception_entries WHERE approver_name = 'Hamza'"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_approval_counts_for_one_order_and_not_for_more_than_its_amount(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        var (order, other) = (OrderTests.Draft(till), OrderTests.Draft(till));
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new PlaceOrder(other));
        await ApproveAsync(till, order.OrderId, 500, "Late");

        Assert.Equal("permission.missing", await till.RefusalAsync(await PayAsync(order, 500.01m)));
        Assert.Equal("permission.missing", await till.RefusalAsync(await PayAsync(other, 500)));
        await till.SendAsync(await PayAsync(order, 500));

        async Task<CompleteSale> PayAsync(OrderDraft one, decimal discount)
        {
            var price = await till.Site.AskAsync(new PriceSale(one.Lines, discount));
            return new CompleteSale(new SaleDraft(Guid.NewGuid(), one.OrderId, one.Lines, discount, [Till.Pay(PaymentMethod.Cash, price.Cash.Total)]));
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_price_says_beforehand_whether_somebody_has_to_approve(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        var sale = till.Example();
        Assert.Null(await NeededAsync(200));
        Assert.Equal(200.01m, await NeededAsync(200.01m));
        await ApproveAsync(till, sale.SaleId, 300, "Late");
        Assert.Null(await NeededAsync(300));
        Assert.Equal(301m, await NeededAsync(301));

        till.Site.Role = StaffRole.Manager;
        Assert.Null(await NeededAsync(301));

        async Task<decimal?> NeededAsync(decimal discount) => (await till.Site.AskAsync(new PriceSale(sale.Lines, discount) { SubjectId = sale.SaleId })).ApprovalNeeded;
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_is_free_needs_no_payment(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Manager;
        var done = await till.SendAsync(new CompleteSale(till.Example() with { BillDiscount = 2_000 }));
        Assert.Equal((0m, 0m, 0m), (done.Net, done.Tax, done.Total));
    }

    [Fact]
    public async Task An_approval_needs_an_amount_and_a_reason()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        till.Site.Role = StaffRole.Manager;
        Assert.Equal("discount.amount-invalid", await till.RefusalAsync(new ApproveDiscount(Guid.NewGuid(), 0, "Late")));
        Assert.Equal("discount.reason-missing", await till.RefusalAsync(new ApproveDiscount(Guid.NewGuid(), 10, " ")));
    }

    private static async Task ApproveAsync(Till till, Guid subject, decimal amount, string reason)
    {
        var before = till.Site.Role;
        till.Site.Role = StaffRole.Manager;
        Assert.Equal(amount, await till.SendAsync(new ApproveDiscount(subject, amount, reason)));
        till.Site.Role = before;
    }
}
