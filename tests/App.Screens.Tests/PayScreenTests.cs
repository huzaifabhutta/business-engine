using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class PayScreenTests(Browser browser)
{
    [Fact]
    public async Task Both_totals_are_shown_before_the_way_of_paying_and_cash_gets_change_and_a_receipt()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");

        // 1,800 with 16% tax in cash, and with 8% digitally. Nothing was chosen yet.
        await Assertions.Expect(Totals(counter)).ToHaveTextAsync(["CashRs 2,088with Rs 288 tax", "Card or phoneRs 1,944with Rs 144 tax"]);
        await Assertions.Expect(counter.Page.Locator(".pay-totals [aria-pressed=true]")).ToHaveCountAsync(0);
        await counter.PictureAsync("pay-1-totals");

        await Totals(counter).First.ClickAsync();
        await counter.FillAsync("Cash received", "2,000");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Take Rs 2,088" })).ToBeDisabledAsync();
        await counter.PressExactlyAsync("Rs 2,500");
        await counter.PictureAsync("pay-2-cash");
        await counter.PressAsync("Take Rs 2,088");
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 412");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000001");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("Tax 16%");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("Table4");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("This is not a tax invoice");
        await counter.PictureAsync("pay-3-receipt");

        await counter.PressExactlyAsync("Done");
        await Assertions.Expect(counter.TableCard("4")).ToContainTextAsync("Free");
        Assert.Equal([new(PaymentMethod.Cash, 2_088, null)], (await SalesAsync(node)).Single().Payments);
    }

    [Fact]
    public async Task A_digital_payment_has_the_lower_tax_and_keeps_its_reference()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await Totals(counter).Last.ClickAsync();
        await counter.Page.Locator(".segments label", new() { HasText = "Raast" }).ClickAsync();
        await counter.FillAsync("Reference", "R-778");
        await counter.PictureAsync("pay-4-digital");
        await counter.PressAsync("Take Rs 1,944");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("Tax 8%");
        Assert.Equal([new(PaymentMethod.Raast, 1_944, "R-778")], (await SalesAsync(node)).Single().Payments);
    }

    [Fact]
    public async Task Equal_shares_always_add_up_and_follow_an_amount_that_someone_types()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        Assert.True(await counter.Page.EvaluateAsync<bool>(
            """
            async () => {
              const { shareEqually } = await import("/screens/amounts.js");
              for (let total = 1; total < 3000; total += 7) for (let count = 1; count <= 20; count++) {
                const parts = shareEqually(total, count);
                if (parts.length !== count || parts.reduce((a, b) => a + b) !== total || Math.max(...parts) - Math.min(...parts) > 1) return false;
              }
              return true;
            }
            """));

        await OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await counter.PressAsync("Share or mix");
        await counter.PressExactlyAsync("One more");
        await Assertions.Expect(Share(counter, 3)).ToHaveValueAsync("696.00");

        // All of them pay by phone, so the lower tax applies. Then one of them has only 500 in cash.
        foreach (var number in new[] { 1, 2, 3 }) await counter.Page.GetByLabel($"How share {number} is paid").SelectOptionAsync("Wallet");
        await Assertions.Expect(Share(counter, 1)).ToHaveValueAsync("648.00");
        await counter.Page.GetByLabel("How share 1 is paid").SelectOptionAsync("Cash");
        await Share(counter, 1).FillAsync("500");
        await Assertions.Expect(Share(counter, 2)).ToHaveValueAsync("794.00");
        await Share(counter, 2).FillAsync("5000");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Finish" })).ToBeDisabledAsync();
        await Share(counter, 2).FillAsync("793.55");
        await counter.PictureAsync("pay-5-shares");
        await counter.PressExactlyAsync("Finish");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("Rs 2,088");
        Assert.Equal(
            [new(PaymentMethod.Cash, 500, null), new(PaymentMethod.Wallet, 793.55m, null), new(PaymentMethod.Wallet, 794.45m, null)],
            (await SalesAsync(node)).Single().Payments);
    }

    [Fact]
    public async Task Guests_pay_for_their_own_dishes_and_all_bills_together_are_the_original()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await OrderAsync(counter, "4", "Chicken Karahi", "Full", naan: 3);
        await counter.PressExactlyAsync("Pay");
        await Assertions.Expect(Totals(counter).First).ToContainTextAsync("Rs 2,227.20");

        await counter.PressAsync("Each for their own");
        await counter.Page.Locator(".split li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "One more" }).ClickAsync();
        await counter.Page.Locator(".split li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "One more" }).ClickAsync();
        await Assertions.Expect(counter.Page.Locator(".split-total")).ToContainTextAsync("Rs 92.80");
        await counter.PictureAsync("pay-6-split");
        await counter.PressExactlyAsync("Pay for these");

        await Assertions.Expect(Totals(counter).First).ToContainTextAsync("Rs 92.80");
        await Totals(counter).First.ClickAsync();
        await counter.PressAsync("Take Rs 92.80");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Next guest");
        await Assertions.Expect(Totals(counter).First).ToContainTextAsync("Rs 2,134.40");
        await Totals(counter).First.ClickAsync();
        await counter.PressAsync("Take Rs 2,134.40");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000002");
        await counter.PressExactlyAsync("Done");
        await Assertions.Expect(counter.TableCard("4")).ToContainTextAsync("Free");

        Assert.Equal([2_134.40m, 92.80m], (await SalesAsync(node)).Select(s => s.Total));
        Assert.Empty(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task A_tablet_without_a_drawer_shows_both_totals_but_takes_no_money()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await OrderAsync(waiter, "4", "Chicken Karahi", "Full");
        await waiter.PressExactlyAsync("Pay");
        await Assertions.Expect(Totals(waiter).Last).ToContainTextAsync("Rs 1,944");
        await waiter.SeesAsync("Payments are taken at the counter.");
        await Totals(waiter).First.ClickAsync();
        await Assertions.Expect(waiter.Page.GetByLabel("Cash received")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_lost_answer_never_charges_twice()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await Totals(counter).First.ClickAsync();

        // The engine gets every attempt, but no answer comes back.
        await counter.Page.RouteAsync("**/v1/commands/CompleteSale", async route =>
        {
            await route.FetchAsync();
            await route.AbortAsync();
        });
        await counter.PressExactlyAsync("Rs 2,500");
        await counter.PressAsync("Take Rs 2,088");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000001");
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 412");
        Assert.Single(await SalesAsync(node));
    }

    [Fact]
    public async Task Only_the_receipt_is_printed_and_a_second_print_says_that_it_is_a_copy()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await counter.Page.EvaluateAsync("() => { window.printed = 0; window.print = () => { window.printed++; }; }");
        await OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await Totals(counter).First.ClickAsync();
        await counter.PressAsync("Take Rs 2,088");
        await counter.PressExactlyAsync("Print");
        await Assertions.Expect(Receipt(counter)).Not.ToContainTextAsync("DUPLICATE");
        await counter.Page.EmulateMediaAsync(new() { Media = Media.Print });
        await Assertions.Expect(counter.Page.Locator("header")).ToBeHiddenAsync();
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Assertions.Expect(Receipt(counter)).ToBeVisibleAsync();
        await counter.PictureAsync("pay-7-paper");
        await counter.Page.EmulateMediaAsync(new() { Media = Media.Screen });

        await counter.PressExactlyAsync("Print");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("DUPLICATE 2");
        Assert.Equal(2, await counter.Page.EvaluateAsync<int>("() => window.printed"));
    }

    internal static ILocator Totals(Tablet tablet) => tablet.Page.Locator(".pay-totals button");

    internal static ILocator Receipt(Tablet tablet) => tablet.Page.Locator(".receipt");

    /// <summary>Opens a table, orders one dish and some naan, and saves it.</summary>
    internal static async Task OrderAsync(Tablet tablet, string table, string dish, string size, int naan = 0)
    {
        await tablet.PressTableAsync(table);
        await tablet.PressExactlyAsync("Karahi & Handi");
        await tablet.PressAsync(dish);
        await tablet.ChooseAsync(size);
        await tablet.PressAsync("Add ·");
        if (naan > 0) await tablet.PressExactlyAsync("Tandoor");
        for (var i = 0; i < naan; i++) await tablet.PressAsync("Naan Rs 40");
        await tablet.Page.Locator(".ticket-foot button").First.ClickAsync();
        await Assertions.Expect(tablet.Page.Locator(".lines .new")).ToHaveCountAsync(0);
    }

    private static ILocator Share(Tablet tablet, int number) => tablet.Page.GetByLabel($"Share {number}", new() { Exact = true });

    private static Task<IReadOnlyList<SaleInfo>> SalesAsync(RestaurantNode node) => node.Node.Counter.AskAsync(new ListSales(null));
}
