using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Microsoft.Playwright;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed partial class CashScreenTests(Browser browser)
{
    [Fact]
    public async Task A_bill_is_found_given_out_again_and_partly_paid_back_with_the_pin_of_a_manager()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayInCashAsync(counter, "4", naan: 3);
        await PayInCashAsync(counter, "5", naan: 0);

        await counter.GoToAsync("Orders");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToHaveCountAsync(2);
        await counter.FillAsync("Invoice number, item or name", "naan");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToHaveCountAsync(1);
        await counter.FillAsync("Invoice number, item or name", "table 4");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToHaveCountAsync(1);
        await Assertions.Expect(counter.Page.Locator(".bill")).ToContainTextAsync("Table 4");
        await counter.PictureAsync("bills-1-list");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Reprint receipt");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("DUPLICATE 2");
        await counter.PressExactlyAsync("Done");

        // Two of three naan were cold. The cashier has no permission for this, and the manager has.
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Select items to refund");
        var more = counter.Page.Locator(".split li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "One more" });
        await more.ClickAsync();
        await more.ClickAsync();
        await counter.FillAsync("Reason", "Cold");
        await Assertions.Expect(counter.Page.Locator("dialog .total")).ToContainTextAsync("Rs 92.80");
        await counter.PictureAsync("bills-2-return");
        await counter.PressExactlyAsync("Refund payment");
        await counter.FillAsync("PIN", RestaurantNode.StaffPin);
        await counter.PressExactlyAsync("Refund payment");
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 92.80");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("Refund");
        await counter.PictureAsync("bills-3-credit-note");
        await counter.PressExactlyAsync("Done");
        await Assertions.Expect(counter.Page.Locator(".bill").First).ToContainTextAsync("Rs -92.80");

        // Only what is left can still come back.
        await counter.PressAsync("LHR-2-000001");
        await counter.SeesAsync("2 refunded");
        await counter.PressExactlyAsync("Select items to refund");
        await counter.SeesAsync("maximum 1");

        var bills = await node.Node.Counter.AskAsync(new ListSales(null));
        Assert.Equal([(DocumentKind.CreditNote, 92.80m), (DocumentKind.Sale, 2_088m), (DocumentKind.Sale, 2_227.20m)], bills.Select(b => (b.Kind, b.Total)));
    }

    [Fact]
    public async Task Counted_cash_is_entered_before_the_expected_amount_is_shown_or_even_sent()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await counter.GoToAsync("Cash drawer");
        await counter.PressExactlyAsync("Opening float");
        await counter.FillAsync("Amount", "5,000");
        await counter.PressExactlyAsync("Save");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Opening float" })).ToHaveCountAsync(0);
        await counter.PressExactlyAsync("Pay out");
        await counter.FillAsync("Amount", "500");
        await counter.FillAsync("Reason", "Gas");
        await counter.PressExactlyAsync("Save");
        await counter.SeesAsync("Saved");
        await counter.GoToAsync("Tables");
        await PayInCashAsync(counter, "4", naan: 0);

        // 5,000 - 500 + 2,088. The page and every answer until the closing are searched for it.
        // An answer that is still on its way when the test ends must not matter, so nobody waits for it in the listener.
        var answers = new ConcurrentQueue<Task<string>>();
        counter.Page.Response += (_, response) =>
        {
            if (response.Url.Contains("/v1/", StringComparison.Ordinal) && !response.Url.EndsWith("/changes", StringComparison.Ordinal)) answers.Enqueue(response.TextAsync());
        };
        await counter.GoToAsync("Cash drawer");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Close day" })).ToBeDisabledAsync();
        await counter.PressExactlyAsync("Count cash");
        await counter.Page.GetByLabel("Rs 5,000", new() { Exact = true }).FillAsync("1");
        await counter.Page.GetByLabel("Rs 500", new() { Exact = true }).FillAsync("3");
        await counter.Page.GetByLabel("Rs 50", new() { Exact = true }).FillAsync("1");
        await counter.Page.GetByLabel("Rs 2", new() { Exact = true }).FillAsync("4");
        await Assertions.Expect(counter.Page.GetByLabel("Counted total")).ToHaveValueAsync("6558");
        await counter.PictureAsync("cash-1-count");
        await counter.PressExactlyAsync("Submit count");
        await counter.SeesAsync("Rs 6,558");
        await counter.PictureAsync("cash-2-counted");
        var text = await counter.Page.Locator("body").InnerTextAsync();
        Assert.DoesNotMatch("6,?588|Expected:", text);
        Assert.NotEmpty(answers);
        Assert.All(await Task.WhenAll(answers), answer => Assert.DoesNotMatch("6588|\"expected\"", Chance().Replace(answer, string.Empty)));

        await counter.PressExactlyAsync("Close day");
        await counter.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Close day" }).ClickAsync();
        await counter.SeesAsync("Rs 30 short");
        await counter.SeesAsync("Expected: Rs 6,588");
        await counter.PictureAsync("cash-3-result");
        Assert.Contains(await Task.WhenAll(answers), answer => Chance().Replace(answer, string.Empty).Contains("6588", StringComparison.Ordinal));

        // Counting again is not possible, because the day will be closed permanently.
        await counter.PressExactlyAsync("Start next day");
        await counter.SeesAsync("has not started yet");
        await counter.PictureAsync("cash-4-next-day");
        await Readable.CheckBothAsync(counter, "cash of a day that has not started");
        foreach (var name in new[] { "Count cash", "Close day" }) await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = name })).ToHaveCountAsync(0);
        Assert.Empty((await node.Node.Counter.AskAsync(new ReadOpenDay())).Holders);
    }

    [Fact]
    public async Task A_day_that_nobody_closed_is_closed_first_and_cash_of_today_is_entered_afterwards()
    {
        var clock = new ManualTime(new DateTimeOffset(2026, 12, 29, 17, 0, 0, TimeSpan.FromHours(5)));
        await using var node = await RestaurantNode.OpenAsync(browser, change: o => o with { Time = clock });
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayInCashAsync(counter, "4", naan: 3);
        await counter.GoToAsync("Cash drawer");
        await counter.SeesAsync("No opening float was entered.");
        await counter.PictureAsync("cash-5-no-float");

        clock.Now += TimeSpan.FromDays(1);
        await counter.Page.ReloadAsync();
        await counter.SignInAsync("Sana", RestaurantNode.StaffPin);
        await counter.GoToAsync("Cash drawer");
        await counter.SeesAsync("was not closed. Count its cash and close it first.");
        await counter.PictureAsync("cash-6-earlier-day");
        foreach (var name in new[] { "Opening float", "Pay in", "Pay out" }) await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = name })).ToHaveCountAsync(0);
        await counter.PressExactlyAsync("Count cash");
        await counter.FillAsync("Counted total", "2227.20");
        await counter.PressExactlyAsync("Submit count");
        await counter.PressExactlyAsync("Close day");
        await counter.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Close day" }).ClickAsync();
        await counter.SeesAsync("Balanced");
        await counter.PressExactlyAsync("Start next day");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Opening float" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_manager_reads_every_report_for_a_day_or_a_period_in_words_of_the_trade()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await PayInCashAsync(counter, "4", naan: 3);
        await PayInCashAsync(counter, "5", naan: 0);
        await counter.GoToAsync("Reports");
        await Assertions.Expect(counter.Page.Locator(".subjects h2")).ToHaveTextAsync(["Sales", "Items", "Operations", "Payments", "Tax"]);
        foreach (var (subject, names) in new (string, string[])[]
        {
            ("Sales", ["Sales summary", "Sales by hour", "Waiter sales", "Table sales"]), ("Items", ["Item sales"]),
            ("Operations", ["Discounts, refunds and voids", "Kitchen preparation time", "Voids by waiter"]), ("Payments", ["Daily cash report", "Payment methods"]), ("Tax", ["Tax"]),
        })
        {
            var section = counter.Page.Locator(".subjects section").Filter(new() { Has = counter.Page.GetByRole(AriaRole.Heading, new() { Name = subject, Exact = true }) });
            await Assertions.Expect(section.Locator("a")).ToHaveTextAsync(names);
        }

        await Readable.CheckBothAsync(counter, "all reports", "reports-all-ur");
        await counter.PictureAsync("reports-all");
        foreach (var (name, expected) in new[]
        {
            ("Payment methods", "Rs 4,315.20"), ("Item sales", "Chicken Karahi, Full"), ("Table sales", "Dine-in"), ("Waiter sales", "Hamza"), ("Tax", "16%"), ("Daily cash report", "Tablet 1"),
        })
        {
            await counter.OpenReportAsync(name);
            await Assertions.Expect(counter.Page.Locator(".report")).ToContainTextAsync(expected);
            await counter.PictureAsync($"reports-{name}");
        }

        await counter.ChoosePeriodAsync("Yesterday");
        await counter.SeesAsync("No data for this period.");

        // The period stays when somebody opens another report.
        await counter.ChoosePeriodAsync("Last 7 days");
        await counter.OpenReportAsync("Item sales");
        await Assertions.Expect(counter.Period).ToHaveValueAsync("reports.week");
        await counter.ShowAllColumnsAsync();
        await Assertions.Expect(counter.Page.Locator(".report tfoot")).ToContainTextAsync("Rs 4,315.20");

        // Two bills with karahi and one of them with naan are not three bills.
        await Assertions.Expect(counter.Page.Locator(".report thead th").Nth(1)).ToHaveTextAsync("Orders");
        Assert.Equal(["Total", "", "5"], (await counter.Page.Locator(".report tfoot td").AllInnerTextsAsync()).Take(3));
    }

    [Fact]
    public async Task A_waiter_without_a_drawer_sees_no_cash_and_no_reports()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(waiter.Page.Locator("header nav a")).ToHaveTextAsync(["Tables", "Takeaway and phone"]);
        await waiter.Page.GotoAsync("/#/reports");
        await waiter.SeesAsync("Hall");
    }

    /// <summary>One full Chicken Karahi, and perhaps some naan.</summary>
    internal static async Task PayInCashAsync(Tablet counter, string table, int naan)
    {
        await PayScreenTests.OrderAsync(counter, table, "Chicken Karahi", "Full", naan);
        await counter.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(counter).First.ClickAsync();
        await counter.PressAsync("Charge Rs");
        await counter.PressExactlyAsync("Done");
        await counter.SeesAsync("Hall");
    }

    [Fact]
    public async Task Cash_of_somebody_with_a_phone_is_received_at_the_counter_and_end_of_day_names_what_is_missing()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        var dishes = (await node.Node.Counter.AskAsync(new ReadMenu())).Dishes;
        var bilal = await Collector.AddAsync(node.Node, "Bilal");
        var held = (await bilal.TakeCashAsync(await bilal.LineAsync(id => dishes.First(d => d.ItemId == id).Sizes[0].SizeId))).Total;
        await counter.GoToAsync("Cash drawer");
        await counter.SeesAsync("Not handed over");
        await bilal.Phone.SendAsync(new OfferCash());
        await counter.SeesAsync("Ready to hand over");
        await counter.PictureAsync("held-1-list");
        await counter.PressExactlyAsync("Receive cash");
        await counter.PictureAsync("held-2-receive");
        await counter.FillAsync("Amount received", (held - 10).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await counter.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Receive cash" }).ClickAsync();
        await counter.SeesAsync("Rs 10 stays in the name of Bilal.");
        Assert.Equal(10, Assert.Single((await node.Node.Counter.AskAsync(new ReadOpenDay())).Held).Amount);

        foreach (var holder in await counter.Page.GetByRole(AriaRole.Button, new() { Name = "Count cash" }).AllAsync())
        {
            await holder.ClickAsync();
            await counter.FillAsync("Counted total", "0");
            await counter.PressExactlyAsync("Submit count");
        }

        await counter.PressExactlyAsync("Close day");
        await counter.SeesAsync("Cash not handed over: Bilal Rs 10");
        await counter.PictureAsync("held-3-close");
    }

    [Fact]
    public async Task A_report_with_hundreds_of_rows_is_complete_and_so_is_its_total()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var total = await node.SellAsync(Enumerable.Range(0, 230).Select(i => ($"Dish {i}", 100m, 1m)));

        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.OpenReportAsync("Item sales");
        await manager.Page.GetByLabel("Groups").SelectOptionAsync("No groups");
        await manager.ShowAllColumnsAsync();
        await Assertions.Expect(manager.Page.Locator(".report tbody tr")).ToHaveCountAsync(230);
        await Assertions.Expect(manager.Page.Locator(".report tfoot")).ToContainTextAsync("230");
        await Assertions.Expect(manager.Page.Locator(".report tfoot")).ToContainTextAsync($"Rs {total:#,0.##}");
    }

    /// <summary>IDs, keys and times, which can have any digits in them.</summary>
    [GeneratedRegex(@"[0-9A-Za-z+/_-]{20,}|\d{4}-\d\d-\d\dT[\d:.]+")]
    private static partial Regex Chance();
}
