using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Receipts;

public sealed class ReceiptTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Only_the_first_copy_is_the_original_and_all_copies_are_recorded(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));

        var original = await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        await till.SendAsync(new SaveItem(till.Large with { Name = "Renamed", Price = new Money(1) }));
        var second = await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Digital));

        Assert.Equal((1, false), (original.CopyNumber, original.IsDuplicate));
        Assert.Equal((2, true, "Ayesha", till.Site.Time.Now), (second.CopyNumber, second.IsDuplicate, second.IssuedBy, second.IssuedAt));
        Assert.Equal(original.Lines, second.Lines);
        Assert.Equal((2_204m, TaxStatus.NotRequired, true), (second.Total, second.TaxResult.Status, second.IsTestMode));

        var copies = (await till.ReadAsync(t => t.Audit.ReadAsync(0, 100, CancellationToken.None))).Where(e => e.Action == "receipt.issued").ToArray();
        Assert.All(copies, e => Assert.Equal((sale.SaleId, till.Site.User), (e.SubjectId, e.UserId)));
        Assert.Collection(copies, e => Assert.Contains("\"copy\":1,\"medium\":\"Paper\"", e.DetailsJson, StringComparison.Ordinal), e => Assert.Contains("\"copy\":2,\"medium\":\"Digital\"", e.DetailsJson, StringComparison.Ordinal));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Asking_twice_with_one_command_gives_one_copy(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        var id = Guid.NewGuid();
        var first = await till.Site.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper), id);
        var repeated = await till.Site.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper), id);

        Assert.Equal((1, 1), (first.CopyNumber, repeated.CopyNumber));
        Assert.Equal(first.Lines, repeated.Lines);
        Assert.Equal(first.Labels, repeated.Labels);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_unpaid_order_has_no_receipt(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        Assert.Equal("receipt.document-unknown", await till.RefusalAsync(new IssueReceipt(order.OrderId, ReceiptMedium.Paper)));
    }
}
