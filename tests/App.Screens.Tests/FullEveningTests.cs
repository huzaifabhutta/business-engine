using System.Globalization;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class FullEveningTests(Browser browser)
{
    private const int Orders = 20;
    private const decimal Karahi = 1_800;
    private const decimal Naan = 40;

    [Fact]
    public async Task A_full_evening_in_the_browser_ends_with_reports_that_all_agree()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await MoveCashAsync(counter, "Opening float", "5000", null);

        // The waiter takes the next order while the guests before are paying. The sums are worked out here, not by the program.
        var (cash, digital) = (0m, 0m);
        await OrderAsync(waiter, 0);
        for (var i = 0; i < Orders; i++)
        {
            var next = i + 1 < Orders ? OrderAsync(waiter, i + 1) : Task.CompletedTask;
            var (inCash, digitally) = await PayAsync(counter, i);
            (cash, digital) = (cash + inCash, digital + digitally);
            await next;
        }

        // One more order, which is cancelled although the kitchen has started.
        await PayScreenTests.OrderAsync(waiter, "9", "Mutton Karahi", "Full");
        await waiter.PressAsync("Cancel order");
        await waiter.FillAsync("Reason for cancellation", "The guests left");
        await waiter.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Cancel order" }).ClickAsync();
        await waiter.FillAsync("PIN", RestaurantNode.StaffPin);
        await waiter.PressExactlyAsync("Void item");
        await waiter.SeesAsync("Order cancelled");

        // The first bill is given out again, and its Karahi is paid back.
        await counter.GoToAsync("Orders");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Reprint receipt");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("DUPLICATE 2");
        await counter.PressExactlyAsync("Done");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Select items to refund");
        await counter.Page.Locator(".split li").First.GetByRole(AriaRole.Button, new() { Name = "One more" }).ClickAsync();
        await counter.FillAsync("Reason", "Burnt");
        await counter.PressExactlyAsync("Refund payment");
        await counter.FillAsync("PIN", RestaurantNode.StaffPin);
        await counter.PressExactlyAsync("Refund payment");
        const decimal PaidBack = Karahi * 1.16m;
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync(Rupees(PaidBack));
        cash -= PaidBack;
        await counter.PressExactlyAsync("Done");
        await MoveCashAsync(counter, "Pay out", "750", "Gas");

        var expected = 5_000 + cash - 750;
        await counter.PressExactlyAsync("Count cash");
        await counter.FillAsync("Counted total", expected.ToString(CultureInfo.InvariantCulture));
        await counter.PressExactlyAsync("Submit count");
        await counter.PressExactlyAsync("Close day");
        await counter.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Close day" }).ClickAsync();
        await counter.SeesAsync("Balanced");
        await counter.SeesAsync($"Expected: {Rupees(expected)}");

        // The manager compares every report of this evening.
        await counter.PressExactlyAsync("Sign out");
        await counter.SignInAsync("Hamza", RestaurantNode.StaffPin);
        await counter.GoToAsync("Reports");
        await counter.PressExactlyAsync("Yesterday");
        foreach (var report in new[] { "Sales summary", "Payment methods", "Tax", "Table sales", "Waiter sales", "Item sales" })
        {
            await OpenReportAsync(counter, report);
            Assert.Equal((report, cash + digital), (report, await ReadAsync(counter, "Total")));
            await counter.PictureAsync($"evening-{report}");
        }

        await OpenReportAsync(counter, "Table sales");
        Assert.Equal(Orders, await ReadAsync(counter, "Orders"));
        await OpenReportAsync(counter, "Item sales");
        Assert.Equal((Orders - 1) + Enumerable.Range(0, Orders).Sum(NaanOf), await ReadAsync(counter, "Quantity"));
        await OpenReportAsync(counter, "Daily cash report");
        Assert.Equal((expected, 0m), (await ReadAsync(counter, "Expected"), await ReadAsync(counter, "Difference")));
        await OpenReportAsync(counter, "Discounts, refunds and voids");
        foreach (var what in new[] { "Refund", "Void", "Receipt reprint" })
            await Assertions.Expect(counter.Page.Locator(".report")).ToContainTextAsync(what);
        await counter.PictureAsync("evening-exceptions");
    }

    private static int NaanOf(int order) => 1 + (order % 4);

    private static string TableOf(int order) => $"{1 + (order % 8)}";

    private static async Task OrderAsync(Tablet waiter, int order)
    {
        await PayScreenTests.OrderAsync(waiter, TableOf(order), "Chicken Karahi", "Full", NaanOf(order));
        await waiter.PressExactlyAsync("Back");
    }

    /// <summary>Pays in cash, by phone, or half and half, which has the tax for cash.</summary>
    private static async Task<(decimal Cash, decimal Digital)> PayAsync(Tablet counter, int order)
    {
        var net = Karahi + (NaanOf(order) * Naan);
        await counter.GoToAsync("Tables");
        await counter.ShowTableAsync(TableOf(order));
        await counter.TableSaysAsync(TableOf(order), "Rs");
        await counter.PressTableAsync(TableOf(order));
        await counter.PressExactlyAsync("Pay");
        (decimal Cash, decimal Digital) paid;
        switch (order % 5)
        {
            case 1 or 3:
                paid = (0, net * 1.08m);
                await PayScreenTests.Totals(counter).Last.ClickAsync();
                await counter.PressAsync($"Charge {Rupees(paid.Digital)}");
                break;
            case 4:
                paid = (1_000, (net * 1.16m) - 1_000);
                await counter.PressAsync("Split payment");
                await counter.Page.GetByLabel("Method of payment 2").SelectOptionAsync("Card");
                await counter.Page.GetByLabel("Payment 1", new() { Exact = true }).FillAsync("1000");
                await counter.PressExactlyAsync("Complete payment");
                break;
            default:
                paid = (net * 1.16m, 0);
                await PayScreenTests.Totals(counter).First.ClickAsync();
                await counter.PressAsync($"Charge {Rupees(paid.Cash)}");
                break;
        }

        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync($"LHR-2-{order + 1:000000}");
        return paid;
    }

    private static async Task MoveCashAsync(Tablet counter, string kind, string amount, string? reason)
    {
        await counter.GoToAsync("Cash drawer");
        await counter.PressExactlyAsync(kind);
        await counter.FillAsync("Amount", amount);
        if (reason is not null) await counter.FillAsync("Reason", reason);
        await counter.PressExactlyAsync("Save");
        await Assertions.Expect(counter.Page.Locator("dialog")).ToHaveCountAsync(0);
    }

    private static async Task OpenReportAsync(Tablet counter, string name)
    {
        await counter.PressExactlyAsync(name);
        await Assertions.Expect(counter.Page.Locator(".page-reports h1")).ToHaveTextAsync(name);
        await Assertions.Expect(counter.Page.Locator(".report table")).ToBeVisibleAsync();
    }

    /// <summary>The sum below a column, or its only value.</summary>
    private static async Task<decimal> ReadAsync(Tablet counter, string column)
    {
        var headers = await counter.Page.Locator(".report th").AllInnerTextsAsync();
        var row = await counter.Page.Locator(".report tfoot tr").CountAsync() > 0 ? ".report tfoot td" : ".report tbody td";
        var text = await counter.Page.Locator(row).Nth(headers.ToList().IndexOf(column)).InnerTextAsync();
        return decimal.Parse(text.Replace("Rs", string.Empty, StringComparison.Ordinal).Trim(), CultureInfo.InvariantCulture);
    }

    private static string Rupees(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"Rs {amount:#,##0.00}").Replace(".00", string.Empty, StringComparison.Ordinal);
}
