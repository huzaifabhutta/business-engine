using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Orders;

public sealed class SplitOrderTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Both_parts_of_a_split_order_are_paid_by_themselves_and_add_up_to_the_original(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (large, small) = (Till.Line(till.Large, 1), Till.Line(till.Small, 5));
        var order = OrderTests.Draft(till) with { Lines = [large, small] };
        await till.SendAsync(new PlaceOrder(order));
        var whole = await till.Site.AskAsync(new PriceSale(order.Lines, 0));

        var (second, part) = (Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(2, await till.SendAsync(new SplitOrder(order.OrderId, 1, second, [new(large.LineId, 1, Guid.NewGuid()), new(small.LineId, 2, part)])));
        var open = (await till.Site.AskAsync(new ListOpenOrders())).ToDictionary(o => o.Content.OrderId);
        var (stays, leaves) = (open[order.OrderId], open[second]);
        Assert.Equal([(small.LineId, 3m)], stays.Content.Lines.Select(l => (l.LineId, l.Quantity)));
        Assert.Equal([(large.LineId, 1m), (part, 2m)], leaves.Content.Lines.Select(l => (l.LineId, l.Quantity)));
        Assert.Equal((order.Channel, stays.Status, 1, stays.PlacedAt), (leaves.Content.Channel, leaves.Status, leaves.Version, leaves.PlacedAt));
        Assert.Equivalent(order.Attributes, leaves.Content.Attributes, strict: true);

        var (first, other) = (await PayAsync(stays), await PayAsync(leaves));
        Assert.Equal((whole.Cash.Net, whole.Cash.Tax, whole.Cash.Total), (first.Net + other.Net, first.Tax + other.Tax, first.Total + other.Total));
        Assert.NotEqual(first.InvoiceNumber, other.InvoiceNumber);
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));

        async Task<CompletedSale> PayAsync(OrderInfo part)
        {
            var price = await till.Site.AskAsync(new PriceSale(part.Content.Lines, 0));
            return await till.SendAsync(new CompleteSale(new SaleDraft(
                Guid.NewGuid(), part.Content.OrderId, part.Content.Lines, 0, [Till.Pay(PaymentMethod.Cash, price.Cash.Total)])));
        }
    }

    [Fact]
    public async Task Any_split_that_is_accepted_changes_no_total()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var seed = Environment.TickCount;
        TestContext.Current.TestOutputHelper?.WriteLine($"Seed: {seed}");
        var random = new Random(seed);
        var (accepted, refused) = (0, 0);
        for (var i = 0; i < 150; i++)
        {
            var lines = Enumerable.Range(0, random.Next(1, 5)).Select(_ => Till.Line(till.Large, random.Next(1, 9)) with
            {
                VariantId = Guid.NewGuid(),
                UnitPrice = random.Next(2) == 0 ? random.Next(1, 3_000) : random.Next(1, 300_000) / 100m,
            }).ToArray();
            var order = OrderTests.Draft(till) with { Lines = lines };
            await till.SendAsync(new PlaceOrder(order));
            var parts = lines.Where(_ => random.Next(2) == 0).Select(l => new SplitLine(l.LineId, random.Next(1, (int)l.Quantity + 1), Guid.NewGuid())).ToArray();
            var second = Guid.NewGuid();
            try { await till.SendAsync(new SplitOrder(order.OrderId, 1, second, parts)); }
            catch (Contracts.Commands.CommandRefusedException problem)
            {
                Assert.Contains(problem.Code, new[] { "order.split-inexact", "order.split-empty" });
                refused++;
                continue;
            }

            accepted++;
            var open = (await till.Site.AskAsync(new ListOpenOrders())).ToDictionary(o => o.Content.OrderId, o => o.Content.Lines);
            var (whole, stays, leaves) = (await PriceAsync(lines), await PriceAsync(open[order.OrderId]), await PriceAsync(open[second]));
            Assert.Equal((whole.Cash.Total, whole.Digital.Total), (stays.Cash.Total + leaves.Cash.Total, stays.Digital.Total + leaves.Digital.Total));
        }

        // Otherwise this test would prove nothing.
        Assert.True(accepted > 20 && refused > 20, $"{accepted} accepted, {refused} refused");

        Task<SalePrice> PriceAsync(IReadOnlyList<SaleLine> lines) => till.Site.AskAsync(new PriceSale(lines, 0));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Splits_that_would_lose_something_are_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (large, small) = (Till.Line(till.Large, 2), Till.Line(till.Small, 3));
        var order = OrderTests.Draft(till) with { Lines = [large, small with { Discount = 10 }] };
        await till.SendAsync(new PlaceOrder(order));

        Assert.Equal("order.split-empty", await RefusalAsync());
        Assert.Equal("order.split-empty", await RefusalAsync(new(large.LineId, 2, Guid.NewGuid()), new(small.LineId, 3, Guid.NewGuid())));
        Assert.Equal("order.split-quantity", await RefusalAsync(new SplitLine(large.LineId, 3, Guid.NewGuid())));
        Assert.Equal("order.split-quantity", await RefusalAsync(new SplitLine(large.LineId, 0, Guid.NewGuid())));
        Assert.Equal("order.split-unknown", await RefusalAsync(new SplitLine(Guid.NewGuid(), 1, Guid.NewGuid())));
        Assert.Equal("order.split-repeated", await RefusalAsync(new(large.LineId, 1, Guid.NewGuid()), new(large.LineId, 1, Guid.NewGuid())));
        Assert.Equal("order.split-inexact", await RefusalAsync(new SplitLine(small.LineId, 1, Guid.NewGuid())));
        Assert.Equal("sale.line-repeated", await RefusalAsync(new SplitLine(large.LineId, 1, large.LineId)));
        Assert.Equal("order.exists", await till.RefusalAsync(new SplitOrder(order.OrderId, 1, order.OrderId, [new(large.LineId, 1, Guid.NewGuid())])));
        Assert.Equal("order.changed-meanwhile", await till.RefusalAsync(new SplitOrder(order.OrderId, 2, Guid.NewGuid(), [new(large.LineId, 1, Guid.NewGuid())])));
        Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));

        var advance = OrderTests.Draft(till) with { Lines = [Till.Line(till.Large, 2)], Advances = [Till.Pay(PaymentMethod.Cash, 100)] };
        await till.SendAsync(new PlaceOrder(advance));
        Assert.Equal("order.split-advance", await till.RefusalAsync(new SplitOrder(advance.OrderId, 1, Guid.NewGuid(), [new(advance.Lines[0].LineId, 1, Guid.NewGuid())])));

        Task<string> RefusalAsync(params SplitLine[] parts) => till.RefusalAsync(new SplitOrder(order.OrderId, 1, Guid.NewGuid(), parts));
    }
}
