using System.Globalization;
using App.Desk.Parts;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed class FullEveningTests
{
    private const int Orders = 12;
    private const decimal Karahi = 1_800;
    private const decimal Naan = 40;

    [Fact]
    public async Task A_full_evening_with_the_keyboard_alone_ends_with_reports_that_all_agree()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
        await using var waiter = await Cashier.SignInAsync(node, "Sana");
        await using var counter = await Cashier.SignInAsync(node, "Hamza", station: "2");
        await counter.PressAsync(DeskKey.F4, DeskKey.F5);
        await counter.TypeAsync("5000");
        await counter.PressAsync(DeskKey.Enter);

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
        await waiter.OpenTableAsync("9");
        await waiter.AddAsync("naan");
        await waiter.PressAsync(DeskKey.F5, DeskKey.F8);
        await waiter.TypeAsync("The guests left");
        await waiter.PressAsync(DeskKey.Enter);
        await waiter.GoToAsync("PIN");
        await waiter.TypeAsync(Cashier.StaffPin);
        await waiter.PressAsync(DeskKey.Enter);
        await waiter.SeesAsync("Order cancelled");

        await counter.PressAsync(DeskKey.F4, DeskKey.F7);
        await counter.TypeAsync("750");
        await counter.GoToAsync("Reason");
        await counter.TypeAsync("Gas");
        await counter.PressAsync(DeskKey.Enter);
        var expected = 5_000 + cash - 750;
        await counter.PressAsync(DeskKey.Enter);
        await counter.GoToAsync("Counted total");
        await counter.TypeAsync(expected.ToString(CultureInfo.InvariantCulture));
        await counter.PressAsync(DeskKey.Enter, DeskKey.F8, DeskKey.Enter);
        await counter.SeesAsync("Balanced");
        await counter.SeesAsync($"Expected: {Rupees(expected)}");

        // Every report of this evening is compared.
        await counter.PressAsync(DeskKey.Enter);
        foreach (var report in new[] { "Sales summary", "Payment methods", "Tax", "Table sales", "Waiter sales", "Item sales" })
            Assert.Equal((report, Rupees(cash + digital)), (report, await ReadAsync(counter, report, "Total")));
        Assert.Equal($"{Orders}", await ReadAsync(counter, "Table sales", "Orders"));
        Assert.Equal($"{Orders + Enumerable.Range(0, Orders).Sum(NaanOf)}", await ReadAsync(counter, "Item sales", "Quantity"));
        Assert.Equal((Rupees(expected), "Rs 0"), (await ReadAsync(counter, "Daily cash report", "Expected"), await ReadAsync(counter, "Daily cash report", "Difference")));
        await ReadAsync(counter, "Discounts, refunds and voids", "Type");
        await counter.SeesAsync("Void");
    }

    private static int NaanOf(int order) => 1 + (order % 3);

    private static string TableOf(int order) => $"{1 + (order % 8)}";

    private static async Task OrderAsync(Cashier waiter, int order)
    {
        await waiter.OpenTableAsync(TableOf(order));
        if (await waiter.LookAsync(d => d.Dialog is not null))
        {
            // The guests before paid while their food was still being made, and have left by now.
            await waiter.PressAsync(DeskKey.Enter);
            await waiter.DoesNotSeeAsync("Enter Free table");
            await waiter.SeesAsync($"{TableOf(order)} · Free");
            await waiter.OpenTableAsync(TableOf(order));
        }

        await waiter.AddAsync("karahi chicken");
        await waiter.PressAsync(DeskKey.Right, DeskKey.Enter);
        for (var i = 0; i < NaanOf(order); i++) await waiter.AddAsync("naan");
        await waiter.PressAsync(DeskKey.F5);
        await waiter.SeesAsync("* Order s");
    }

    /// <summary>Pays in cash, by phone, or partly each, which has the tax for cash.</summary>
    private static async Task<(decimal Cash, decimal Digital)> PayAsync(Cashier counter, int order)
    {
        var net = Karahi + (NaanOf(order) * Naan);
        await counter.PressAsync(DeskKey.F1);
        for (var i = 0; i < 400 && !(await counter.RowsAsync("Tables")).Any(r => r.StartsWith($"{TableOf(order)} · Sana", StringComparison.Ordinal) && r.Contains(Rupees(net), StringComparison.Ordinal)); i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        await counter.OpenTableAsync(TableOf(order));
        await counter.PressAsync(DeskKey.F6);
        (decimal Cash, decimal Digital) paid;
        switch (order % 3)
        {
            case 1:
                paid = (0, net * 1.08m);
                await counter.PressAsync(DeskKey.F6);
                break;
            case 2:
                paid = (1_000, (net * 1.16m) - 1_000);
                await counter.PressAsync(DeskKey.F7);
                await counter.GoToAsync("Method of payment 2");
                await counter.PressAsync(DeskKey.Right);
                await counter.GoToAsync("Payment 1");
                await counter.TypeAsync("1000");
                break;
            default:
                paid = (net * 1.16m, 0);
                await counter.PressAsync(DeskKey.F5);
                break;
        }

        await counter.PressAsync(DeskKey.Enter);
        await counter.SeesAsync($"== Receipt LHR-2-{order + 1:000000} ==");
        await counter.PressAsync(DeskKey.Enter);
        await counter.SeesAsync("== Tables ==");
        return paid;
    }

    private static async Task<string> ReadAsync(Cashier counter, string report, string column)
    {
        await counter.GoToAsync("Reports");
        await counter.ChooseAsync(report);
        await counter.SeesAsync($"== {report} ==");
        return await counter.LookAsync(d =>
        {
            var table = d.Screen.Parts.OfType<TablePart>().Single();
            var index = table.Columns.Select(c => c.Title).ToList().IndexOf(column);
            return table.Totals.Count > 0 ? table.Totals[index] : table.Rows[0][index];
        });
    }

    private static string Rupees(decimal amount) => $"Rs {amount.ToString(decimal.Truncate(amount) == amount ? "#,0" : "#,0.00", CultureInfo.InvariantCulture)}";
}
