using System.Text.RegularExpressions;
using App.Desk.Parts;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Modules.Restaurant;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed partial class ClosingTests
{
    [Fact]
    public async Task Counted_cash_is_entered_before_the_expected_amount_is_shown_or_even_sent()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2", line: line);
        await cashier.PressAsync(DeskKey.F4, DeskKey.F5);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("5,000");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("(F5 Opening float)");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.TypeAsync("500");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Reason");
        await cashier.TypeAsync("Gas");
        await cashier.PressAsync(DeskKey.Enter);
        await PayTests.OpenBillAsync(cashier, "karahi chicken");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.F4);

        // 5,000 - 500 + 2,088. Neither the screen nor any answer contains it until the closing.
        await cashier.SeesAsync("Not counted");
        await cashier.PressInVainAsync(DeskKey.F8);
        await cashier.PressAsync(DeskKey.Enter);
        foreach (var (note, pieces) in new[] { ("Rs 5,000 ×", "1"), ("Rs 500 ×", "3"), ("Rs 50 ×", "1"), ("Rs 2 ×", "4") })
        {
            await cashier.GoToAsync(note);
            await cashier.TypeAsync(pieces);
        }

        await cashier.SeesAsync("Counted total: [6558]");
        await cashier.ReplaceAsync("four");
        await cashier.SeesAsync("Counted total: []");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ReplaceAsync("4");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Counted: Rs 6,558");
        Assert.DoesNotMatch(Expected(), await cashier.ReadAsync());
        Assert.NotEmpty(line.Answers);
        Assert.All(line.Answers, answer => Assert.DoesNotMatch(Expected(), Chance().Replace(answer, string.Empty)));

        // A look at another screen and another language do not lose it.
        await cashier.PressAsync(DeskKey.F1, DeskKey.F12, DeskKey.F12, DeskKey.F4);
        await cashier.SeesAsync("Counted: Rs 6,558");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("will be closed permanently");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Rs 30 short");
        await cashier.SeesAsync("Expected: Rs 6,588");
        Assert.Contains(line.Answers, answer => Expected().IsMatch(Chance().Replace(answer, string.Empty)));
        Assert.DoesNotContain("Reports of this day", await cashier.ReadAsync(), StringComparison.Ordinal);
        await cashier.PressAsync(DeskKey.F5);

        // Tomorrow cannot be closed today. Only its opening float can be entered.
        await cashier.SeesAsync("has not started yet");
        await cashier.PressInVainAsync(DeskKey.F8);
        await cashier.DoesNotSeeAsync("Not counted");
        Assert.Empty((await node.Counter.AskAsync(new ReadOpenDay())).Holders);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("1000");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Rs 1,000");
        await cashier.PressInVainAsync(DeskKey.F8);
    }

    [Fact]
    public async Task A_day_that_nobody_closed_is_closed_first_and_cash_of_today_is_entered_afterwards()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var clock = new ManualTime(DateTimeOffset.UtcNow);
        node.Change = options => options with { Time = clock };
        await node.RestartAsync(null, new RestaurantModule());
        await using var first = await Cashier.SignInAsync(node, "Sana", station: "2");
        await PayTests.OpenBillAsync(first, "karahi chicken");
        await first.PressAsync(DeskKey.F5, DeskKey.Enter);
        await first.SeesAsync("== Receipt LHR-2-000001 ==");
        await first.PressAsync(DeskKey.F4);
        await first.SeesAsync("No opening float was entered.");

        clock.Now += TimeSpan.FromDays(1);
        await first.PressAsync(DeskKey.F11);
        await first.SeesAsync("Select your account");
        await first.SignInAsync("Sana", Cashier.StaffPin);
        await first.PressAsync(DeskKey.F4);
        await first.SeesAsync("was not closed. Count its cash and close it first.");
        foreach (var key in new[] { DeskKey.F5, DeskKey.F6, DeskKey.F7 }) await first.PressInVainAsync(key);
        await first.PressAsync(DeskKey.Enter);
        await first.GoToAsync("Counted total");
        await first.TypeAsync("2088");
        await first.PressAsync(DeskKey.Enter, DeskKey.F8, DeskKey.Enter);
        await first.SeesAsync("Balanced");
        await first.PressAsync(DeskKey.F5);
        await first.SeesAsync("Not counted");
        await first.PressAsync(DeskKey.F5);
        await first.SeesAsync("== Opening float ==");
    }

    [Fact]
    public async Task What_was_moved_without_a_sale_stands_in_the_ledger_with_its_reason_its_time_and_its_person()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F4);
        await cashier.SeesAsync("No opening float, pay in or pay out yet.");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("5000");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.F7);
        await cashier.TypeAsync("350");
        await cashier.GoToAsync("Reason");
        await cashier.TypeAsync("Gas");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Collection(
            await cashier.RowsAsync("Cash movements"),
            r => Assert.Matches(@"^Pay out: Gas · Counter PC · \d\d:\d\d · Sana · −Rs 350$", r),
            r => Assert.Matches(@"^Opening float · Counter PC · \d\d:\d\d · Sana · Rs 5,000$", r));
    }

    [Fact]
    public async Task Notes_are_counted_with_the_arrows_and_plus_and_minus_and_stay_after_a_look_at_another_page()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F4);
        await cashier.SeesAsync("Not counted");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.Plus, DeskKey.Plus, DeskKey.Down, DeskKey.Plus, DeskKey.Down, DeskKey.Plus, DeskKey.Minus);
        await cashier.SeesAsync("== Count cash: This drawer ==");
        await cashier.SeesAsync("Counted total Rs 11,000");
        await cashier.PressAsync(DeskKey.F1, DeskKey.F4, DeskKey.Enter);
        await cashier.SeesAsync("Rs 5,000 ×: [2]");
        await cashier.SeesAsync("Rs 500 ×: []");
        await cashier.SeesAsync("Counted total Rs 11,000");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("Not counted");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.Enter);
        await cashier.SeesAsync("Counted: Rs 11,000");
    }

    [Fact]
    public async Task A_closing_whose_answer_got_lost_closes_only_one_day_and_still_shows_the_result()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine { Only = "CloseDay" };
        await using var cashier = await Cashier.SignInAsync(node, "Hamza", station: "2", line: line);
        var day = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await cashier.PressAsync(DeskKey.F4, DeskKey.Enter);
        await cashier.GoToAsync("Counted total");
        await cashier.TypeAsync("0");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.F8);
        line.Lost = 3;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! No connection. Nothing was lost.");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Balanced");
        Assert.Equal(day.AddDays(1), (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate);

        // The reports of the day that was closed, and not of the new one.
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Sales summary ==");
        await cashier.SeesAsync($"From: [{day:dd-MM-yyyy}]");
        await cashier.SeesAsync("* Yesterday");
    }

    [Fact]
    public async Task The_cash_is_shown_although_a_newer_answer_is_still_on_its_way()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2", line: line);
        await cashier.SeesAsync("F4 Cash");

        // The first answer waits until something new made the screen ask again, and that second answer comes later still.
        var (isHeld, first, second, asked) = (new TaskCompletionSource(), new TaskCompletionSource(), new TaskCompletionSource(), 0);
        line.After = path => path.EndsWith("/ReadOpenDay", StringComparison.Ordinal) ? Interlocked.Increment(ref asked) switch
        {
            1 => Hold(isHeld, first.Task),
            2 => Hold(first, second.Task),
            _ => Task.CompletedTask,
        } : Task.CompletedTask;
        await cashier.PressWithoutWaitingAsync(DeskKey.F4);
        await isHeld.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        await node.Counter.SendAsync(new MoveCash(node.Counter.Device, CashMoveKind.PaidIn, 100, "Change"));
        try
        {
            await cashier.SeesAsync("Not counted");
        }
        finally
        {
            first.TrySetResult();
            second.SetResult();
        }

        static Task Hold(TaskCompletionSource reached, Task until)
        {
            reached.TrySetResult();
            return until;
        }
    }

    [Fact]
    public async Task An_old_answer_does_not_ask_for_the_opening_cash_again()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2", line: line);
        await cashier.PressAsync(DeskKey.F4);
        await cashier.SeesAsync("Not counted");

        // Something happens elsewhere. What this computer reads about it is held back until the opening cash was entered.
        var (isHeld, goOn, held) = (new TaskCompletionSource(), new TaskCompletionSource(), 0);
        line.After = path =>
        {
            if (!path.EndsWith("/ReadOpenDay", StringComparison.Ordinal) || Interlocked.Increment(ref held) != 1) return Task.CompletedTask;
            isHeld.SetResult();
            return goOn.Task;
        };
        await node.Counter.SendAsync(new MoveCash(node.Counter.Device, CashMoveKind.PaidIn, 100, "Change"));
        await isHeld.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("200");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("(F5 Opening float)");
        var canEnter = new List<bool>();
        await cashier.LookAsync(d =>
        {
            d.Screen.PropertyChanged += (_, _) => canEnter.Add(d.Screen.Actions.Single(a => a.Key == DeskKey.F5).IsEnabled);
            return true;
        });
        goOn.SetResult();
        await Task.Delay(500, TestContext.Current.CancellationToken);
        var shown = await cashier.LookAsync(_ => canEnter.ToArray());
        Assert.NotEmpty(shown);
        Assert.DoesNotContain(true, shown);
    }

    [Fact]
    public async Task Someone_who_sold_meanwhile_must_be_counted_too()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var first = await Cashier.SignInAsync(node, "Sana", station: "2");
        await using var second = await Cashier.SignInAsync(node, "Hamza", station: "3");
        await first.PressAsync(DeskKey.F4, DeskKey.F5);
        await first.TypeAsync("200");
        await first.PressAsync(DeskKey.Enter);
        await first.SeesAsync("(F5 Opening float)");
        await first.PressAsync(DeskKey.Enter);
        await first.GoToAsync("Counted total");
        await first.TypeAsync("200");
        await first.PressAsync(DeskKey.Enter);
        await first.SeesAsync("| F8 Close day");

        await second.PressAsync(DeskKey.F4, DeskKey.F5);
        await second.TypeAsync("100");
        await second.PressAsync(DeskKey.Enter);
        await first.SeesAsync("| (F8 Close day)");
        Assert.Equal(2, (await first.RowsAsync("Drawer or employee")).Length);
        await first.PressInVainAsync(DeskKey.F8);
    }

    [Fact]
    public async Task The_drawer_opens_without_a_sale_only_at_its_own_computer_and_with_a_reason()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F4);
        Assert.DoesNotContain("Open drawer", await cashier.ReadAsync(), StringComparison.Ordinal);
        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC").DeviceId;
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", false)]));
        await cashier.PressAsync(DeskKey.F1, DeskKey.F4);
        await cashier.SeesAsync("Not counted");
        Assert.DoesNotContain("Open drawer", await cashier.ReadAsync(), StringComparison.Ordinal);
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", true)]));
        await cashier.PressAsync(DeskKey.F1, DeskKey.F4, DeskKey.Plus);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("Change for a guest");
        await cashier.PressAsync(DeskKey.Enter);
        for (var i = 0; i < 400 && printer.Paper.DrawerPulses == 0; i++) await Task.Delay(20, TestContext.Current.CancellationToken);

        // Once at each of the two wires, because nobody knows which one a drawer uses.
        Assert.Equal(2, printer.Paper.DrawerPulses);
    }

    [Fact]
    public async Task Cash_of_somebody_with_a_phone_is_received_at_the_counter_and_a_missing_part_stays_theirs()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        var dishes = (await node.Counter.AskAsync(new ReadMenu())).Dishes;
        var bilal = await Collector.AddAsync(node, "Bilal");
        var held = (await bilal.TakeCashAsync(await bilal.LineAsync(id => dishes.First(d => d.ItemId == id).Sizes[0].SizeId))).Total;
        await cashier.PressAsync(DeskKey.F4);
        await cashier.SeesAsync("Cash held by staff");
        await cashier.SeesAsync("Not handed over");
        await bilal.Phone.SendAsync(new OfferCash());
        await cashier.SeesAsync("Ready to hand over");

        await cashier.ClickAsync("Cash held by staff", "Bilal");
        await cashier.SeesAsync("Receive cash from Bilal");
        await cashier.TypeAsync((held - 10).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Rs 10 stays in the name of Bilal.");
        Assert.Equal(10, Assert.Single((await node.Counter.AskAsync(new ReadOpenDay())).Held).Amount);

        // Somebody else was faster.
        await cashier.ClickAsync("Cash held by staff", "Bilal");
        await cashier.TypeAsync("10");
        await node.Counter.SendAsync(new ReceiveCash(bilal.User, 10, 10));
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("The amount held has changed.");
        await cashier.DoesNotSeeAsync("Cash held by staff");
    }

    [Fact]
    public async Task A_waiter_without_a_drawer_sees_no_cash_and_no_reports()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var waiter = await Cashier.SignInAsync(node, "Sana");
        Assert.Equal([DeskKey.F1, DeskKey.F2, DeskKey.F9, DeskKey.F12, DeskKey.F11], await waiter.LookAsync(d => d.Navigation.Select(a => a.Key).ToArray()));
    }

    [GeneratedRegex("6,?588|Expected:|\"expected\"")]
    private static partial Regex Expected();

    /// <summary>IDs, keys and times, which can have any digits in them.</summary>
    [GeneratedRegex(@"[0-9A-Za-z+/_-]{20,}|\d{4}-\d\d-\d\dT[\d:.]+")]
    private static partial Regex Chance();
}
