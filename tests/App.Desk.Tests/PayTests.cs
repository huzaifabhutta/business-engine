using App.Desk.Parts;
using App.Desk.Words;
using App.Site.Tests;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace App.Desk.Tests;

public sealed class PayTests
{
    [Fact]
    public async Task Cash_gets_change_and_only_enough_is_taken()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await OpenBillAsync(node, "karahi chicken");

        // 1,800 with 16% tax in cash, and with 8% digitally. Nothing is chosen yet, so Enter takes no money.
        await cashier.SeesAsync("* Cash · with Rs 288 tax · Rs 2,088\n");
        await cashier.SeesAsync("- Card or phone · with Rs 144 tax · Rs 1,944\n");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Empty(await SalesAsync(node));
        await cashier.TypeAsync("2,000");
        await cashier.SeesAsync("Change –");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Notes");
        Assert.Equal(["Rs 2,088", "Rs 2,100", "Rs 2,500", "Rs 3,000", "Rs 5,000"], await cashier.RowsAsync("Notes"));
        await cashier.PressAsync(DeskKey.Right, DeskKey.Right, DeskKey.Space);
        await cashier.SeesAsync("Change Rs 412");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.SeesAsync("Change Rs 412");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("4 · Free");
        Assert.Equal([new(PaymentMethod.Cash, 2_088, null)], Assert.Single(await SalesAsync(node)).Payments);
    }

    [Fact]
    public async Task A_digital_payment_has_the_lower_tax_and_keeps_its_reference()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F6, DeskKey.Right);
        await cashier.GoToAsync("Reference");
        await cashier.TypeAsync("R-778");
        await cashier.SeesAsync("Enter Take Rs 1,944");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.DoesNotContain("Change", await cashier.ReadAsync(), StringComparison.Ordinal);
        Assert.Equal([new(PaymentMethod.Raast, 1_944, "R-778")], Assert.Single(await SalesAsync(node)).Payments);
    }

    [Fact]
    public async Task Equal_shares_always_add_up_and_follow_an_amount_that_someone_types()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F7, DeskKey.Up);
        await cashier.SeesAsync("Share 3: [696]");
        await cashier.PressAsync(DeskKey.Down, DeskKey.Down);
        await cashier.SeesAsync("How many payments?: [1]");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("3");

        // All of them pay by phone, so the lower tax applies. Then one of them has only 500 in cash.
        foreach (var number in new[] { 1, 2, 3 })
        {
            await cashier.GoToAsync($"How share {number} is paid");
            await cashier.PressAsync(DeskKey.Right, DeskKey.Right, DeskKey.Right);
        }

        await cashier.SeesAsync("Share 1: [648]");
        await cashier.SeesAsync("Total Rs 1,944");
        await cashier.GoToAsync("How share 1 is paid");
        await cashier.PressAsync(DeskKey.Left, DeskKey.Left, DeskKey.Left);
        await cashier.GoToAsync("Share 1");
        await cashier.TypeAsync("500");
        await cashier.SeesAsync("Share 2: [794]");
        await cashier.GoToAsync("Share 2");
        await cashier.TypeAsync("5000");
        await cashier.SeesAsync("Share 3: [0]");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ReplaceAsync("793.555");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ReplaceAsync("1588");
        await cashier.SeesAsync("Share 3: [0]");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Share 3");
        await cashier.TypeAsync("700");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ReplaceAsync(string.Empty);
        await cashier.GoToAsync("Share 2");
        await cashier.TypeAsync("793.55");
        await cashier.SeesAsync("Share 3: [794.45]");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.Equal(
            [new(PaymentMethod.Cash, 500, null), new(PaymentMethod.Wallet, 793.55m, null), new(PaymentMethod.Wallet, 794.45m, null)],
            Assert.Single(await SalesAsync(node)).Payments);
    }

    [Fact]
    public async Task Guests_pay_for_their_own_dishes_and_all_bills_together_are_the_original()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "karahi chicken", "naan", "naan", "naan");
        await cashier.SeesAsync("Cash · with Rs 307.20 tax · Rs 2,227.20");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("Nothing chosen yet");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ChooseAsync("Naan");

        // The price of the first one arrives after the second, and must not take its place.
        var (goOn, asked, answered) = (new TaskCompletionSource(), 0, 0);
        line.Before = path => path.EndsWith("PriceSale", StringComparison.Ordinal) && Interlocked.Increment(ref asked) == 1 ? goOn.Task : Task.CompletedTask;
        line.After = path =>
        {
            if (path.EndsWith("PriceSale", StringComparison.Ordinal)) Interlocked.Increment(ref answered);
            return Task.CompletedTask;
        };
        await cashier.PressWithoutWaitingAsync(DeskKey.Space);
        await cashier.PressWithoutWaitingAsync(DeskKey.Plus);
        await cashier.SeesAsync("Cash Rs 92.80");
        goOn.SetResult();
        for (var i = 0; i < 200 && Volatile.Read(ref answered) < 2; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal(2, answered);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Contains("Cash Rs 92.80", await cashier.ReadAsync(), StringComparison.Ordinal);
        await cashier.PressAsync(DeskKey.Plus, DeskKey.Plus, DeskKey.Minus);
        await cashier.SeesAsync("* 2 · Naan · of 3 · ✓");
        await cashier.SeesAsync("Cash Rs 92.80");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("· Rs 92.80");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.SeesAsync("Enter Next guest");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("· Rs 2,134.40");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000002 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("4 · Free");
        Assert.Equal([92.80m, 2_134.40m], (await SalesAsync(node)).OrderBy(s => s.CompletedAt).Select(s => s.Total));
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public void Shares_are_exact_to_the_paisa_and_nearly_equal()
    {
        for (var total = 0.01m; total < 30; total += 0.07m)
        {
            for (var count = 1; count <= 20; count++)
            {
                var parts = Amounts.ShareEqually(total, count);
                Assert.Equal((count, total), (parts.Length, parts.Sum()));
                Assert.True(parts.Max() - parts.Min() <= 0.01m);
            }
        }
    }

    [Theory]
    [InlineData("2,088", "2088")]
    [InlineData(" 92.80 ", "92.80")]
    [InlineData("92.800", "92.80")]
    [InlineData("0", "0")]
    [InlineData("92.805", null)]
    [InlineData("-5", null)]
    [InlineData("1e5", null)]
    [InlineData("", null)]
    [InlineData("99999999999999999999999999999999", null)]
    public void An_amount_is_read_exactly_or_not_at_all(string text, string? expected) =>
        Assert.Equal(expected is null ? null : decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), Amounts.Read(text));

    internal static Task<IReadOnlyList<SaleInfo>> SalesAsync(TestNode node) => node.Counter.AskAsync(new ListSales(null));

    /// <summary>Someone at the counter has an order of table 4 open for payment. A dish with sizes is taken full.</summary>
    internal static async Task<Cashier> OpenBillAsync(TestNode node, params string[] dishes) => await OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2"), dishes);

    internal static async Task<Cashier> OpenBillAsync(Cashier cashier, params string[] dishes)
    {
        await cashier.OpenTableAsync("4");
        foreach (var dish in dishes)
        {
            await cashier.AddAsync(dish);
            if (dish.Contains("karahi", StringComparison.Ordinal)) await cashier.PressAsync(DeskKey.Right, DeskKey.Enter);
        }

        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order s");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("== Pay: Table 4 ==");
        return cashier;
    }
}
