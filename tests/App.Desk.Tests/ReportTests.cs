using App.Desk.Parts;
using App.Desk.Reports;
using App.Desk.Words;
using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed class ReportTests
{
    [Fact]
    public async Task A_manager_reads_every_report_for_a_day_or_a_period_in_words_of_the_trade()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Hamza", station: "2"), "karahi chicken", "naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.SeesAsync("== Sales summary ==");
        await cashier.SeesAsync("Rs 2,134.40");
        Assert.Equal(
            ["Daily cash report", "Sales summary", "Sales by hour", "Payment methods", "Tax", "Discounts, refunds and voids", "Table sales", "Waiter sales", "Item sales",
             "Kitchen preparation time", "Voids by waiter"], await cashier.RowsAsync("Reports"));
        foreach (var (report, expected) in new[]
        {
            ("Payment methods", "Cash · "), ("Tax", "16%"), ("Table sales", "Dine-in"), ("Waiter sales", "Hamza"), ("Item sales", "Chicken Karahi, Full"), ("Daily cash report", "Counter PC"),
            ("Sales by hour", $"{(await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate.DayOfWeek}"),
        })
        {
            await cashier.GoToAsync("Reports");
            await cashier.ChooseAsync(report);
            await cashier.SeesAsync($"== {report} ==");
            await cashier.SeesAsync(expected);
        }

        await cashier.ChooseAsync("Item sales");
        await cashier.SeesAsync("== Item sales ==");
        await cashier.SeesAsync(" = Total");
        await cashier.GoToAsync("Date");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.SeesAsync("No data for this period.");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.SeesAsync("* Last 7 days");
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await cashier.SeesAsync($"From: [{today.AddDays(-6):dd-MM-yyyy}]");
        await cashier.SeesAsync("Chicken Karahi, Full");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.SeesAsync("Chicken Karahi, Full");
        await cashier.SeesAsync($"From: [01-{today:MM-yyyy}]");
        await cashier.SeesAsync($"To: [{today:dd-MM-yyyy}]");
    }

    [Fact]
    public async Task Tables_and_reports_still_name_someone_who_was_removed()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var sana = await PayTests.OpenBillAsync(node, "naan");
        await sana.PressAsync(DeskKey.F5, DeskKey.Enter);
        await sana.SeesAsync("== Receipt LHR-2-000001 ==");
        await sana.OpenTableAsync("5");
        await sana.AddAsync("naan");
        await sana.PressAsync(DeskKey.F5);
        await sana.SeesAsync("* Order s");
        await using var hamza = await Cashier.SignInAsync(node, "Hamza");
        await node.Counter.SendAsync(new RemoveStaffMember(node.Staff[StaffRole.Operator]));

        await hamza.PressAsync(DeskKey.F1);
        await hamza.SeesAsync(" · 5 · Sana · ");
        await hamza.PressAsync(DeskKey.ControlR);
        await hamza.ChooseAsync("Waiter sales");
        await hamza.SeesAsync("Sana");
    }

    [Fact]
    public void Numbers_of_bills_of_single_items_are_never_added_up()
    {
        var table = new ReportTable(
            [new("Item", ColumnKind.Text), new("OnBills", ColumnKind.Quantity), new("Quantity", ColumnKind.Quantity)], [["Karahi", 2m, 2m], ["Naan", 1m, 3m]]);
        Assert.Equal(["Total", "", "5"], new ReportCells(new DeskWords([]), []).Write(table).Totals);
    }

    [Fact]
    public async Task Days_can_be_typed_and_something_that_is_no_day_is_not_asked_for()
    {
        await using var node = await Cashier.OpenRestaurantAsync();

        // When the connection for changes begins, everything is read again. Here only the days may be a reason to ask.
        using var line = new BadLine { Before = path => path.EndsWith("/changes", StringComparison.Ordinal) ? Task.Delay(Timeout.Infinite) : Task.CompletedTask };
        await using var cashier = await Cashier.SignInAsync(node, "Hamza", station: "2", line: line);
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.SeesAsync("* Today");
        await cashier.GoToAsync("From");
        var asked = line.Count("RunReport");
        await cashier.TypeAsync("31-2-2026");
        await cashier.SeesAsync("Enter a date such as 31-12-2026.");
        await cashier.SeesAsync("* Other dates");
        Assert.Equal(asked, line.Count("RunReport"));
        await cashier.ReplaceAsync("1/2/2026");
        await cashier.SeesAsync("No data for this period.");
        Assert.True(line.Count("RunReport") > asked);
    }

    [Fact]
    public async Task A_slow_answer_never_takes_the_place_of_a_later_one()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Hamza", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt");
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.SeesAsync("Rs 46.40");
        await cashier.GoToAsync("Date");

        // The report of yesterday is held back until the one of 7 days is there.
        var (goOn, asked) = (new TaskCompletionSource(), 0);
        line.Before = path => path.EndsWith("RunReport", StringComparison.Ordinal) && Interlocked.Increment(ref asked) == 1 ? goOn.Task : Task.CompletedTask;
        await cashier.PressWithoutWaitingAsync(DeskKey.Right);
        await cashier.PressWithoutWaitingAsync(DeskKey.Right);
        for (var i = 0; i < 400 && line.Answers.Count(a => a.Contains("\"columns\"", StringComparison.Ordinal)) < 2; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        goOn.SetResult();
        await cashier.PressAsync(DeskKey.Tab);
        await cashier.SeesAsync("* Last 7 days");
        await cashier.SeesAsync("Rs 46.40");
        Assert.DoesNotContain("No data for this period.", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_kind_of_business_has_its_own_reports_and_no_report_shows_an_id()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Hamza");
        await cashier.PressAsync(DeskKey.ControlR);
        foreach (var report in new[] { "Sales by item", "Stock", "Sales summary" })
        {
            await cashier.GoToAsync("Reports");
            await cashier.ChooseAsync(report);
            await cashier.SeesAsync($"== {report} ==");
            var columns = await cashier.LookAsync(d => d.Screen.Parts.OfType<TablePart>().Single().Columns);
            Assert.NotEmpty(columns);
            Assert.DoesNotContain(columns, c => c.Title.EndsWith("Id", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Without_a_connection_no_numbers_of_other_days_stay_on_the_screen()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Hamza", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt");
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.SeesAsync("Rs 46.40");
        line.Before = path => path.EndsWith("RunReport", StringComparison.Ordinal) ? Task.FromException(new HttpRequestException("No network.")) : Task.CompletedTask;
        await cashier.GoToAsync("Date");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.SeesAsync("! No connection.");
        await cashier.DoesNotSeeAsync("Rs 46.40");
        Assert.DoesNotContain("No data for this period.", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reports_that_could_not_be_opened_appear_when_the_connection_is_back()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Hamza", station: "2", line: line);
        line.Before = path => path.EndsWith("ListReports", StringComparison.Ordinal) ? Task.FromException(new HttpRequestException("No network.")) : Task.CompletedTask;
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.SeesAsync("! No connection.");
        Assert.Empty(await cashier.RowsAsync("Reports"));
        line.Before = null;
        await node.Counter.SendAsync(new MoveCash(await cashier.LookAsync(d => d.Client.Identity.DeviceId), CashMoveKind.PaidIn, 100, "Change"));
        await cashier.SeesAsync("== Sales summary ==");
    }

    [Fact]
    public async Task A_report_with_hundreds_of_rows_is_complete_and_can_be_read_with_the_keyboard()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var menu = await node.Counter.AskAsync(new ReadMenu());
        var lines = new List<SaleLine>();
        for (var i = 0; i < 230; i++)
        {
            var item = Sample.Item($"L{i}", $"Dish {i}", 100);
            var size = new DishSize(Guid.NewGuid(), null, 100);
            await node.SendInsideAsync(new SaveItem(item));
            await node.SendInsideAsync(new SaveDish(new Dish(item.ItemId, menu.Groups[0].GroupId, i, true, [size])));
            lines.Add(new SaleLine(Guid.NewGuid(), item.ItemId, size.SizeId, null, item.Name, 1, 100, 0, item.TaxCategory));
        }

        var price = await node.Counter.AskAsync(new PriceSale(lines, 0));
        await node.SendInsideAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, lines, 0, [new Payment(PaymentMethod.Cash, price.Cash.Total, null)])));
        await using var cashier = await Cashier.SignInAsync(node, "Hamza");
        await cashier.PressAsync(DeskKey.ControlR);
        await cashier.GoToAsync("Reports");
        await cashier.ChooseAsync("Item sales");
        await cashier.SeesAsync("== Item sales ==");
        var table = await cashier.LookAsync(d => d.Screen.Parts.OfType<TablePart>().Single());
        Assert.Equal(230, table.Rows.Count);
        Assert.Contains("230", table.Totals);
        Assert.Contains($"Rs {price.Cash.Total:#,0.##}", table.Totals);
        await cashier.PressAsync(DeskKey.BackTab);
        Assert.Equal(0, table.Index);
        await cashier.PressAsync(DeskKey.PageDown, DeskKey.Down);
        Assert.Equal(21, table.Index);
        for (var i = 0; i < 12; i++) await cashier.PressAsync(DeskKey.PageDown);
        Assert.Equal(229, table.Index);
    }
}
