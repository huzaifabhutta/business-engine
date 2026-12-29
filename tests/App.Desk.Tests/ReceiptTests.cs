using System.Collections.Concurrent;
using System.Diagnostics;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using App.Site.Tests.Taxes;
using Engine.Contracts.Devices;

namespace App.Desk.Tests;

public sealed class ReceiptTests
{
    [Fact]
    public async Task The_receipt_comes_out_at_the_printer_of_the_counter_and_a_second_one_is_a_copy()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "naan");
        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC").DeviceId;
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", true)]));
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("The receipt comes out of the printer Till.");
        await UntilAsync(() => printer.Paper is { Pieces.Count: 1, DrawerPulses: > 0 });
        Assert.True(await cashier.LookAsync(d => ((IPictureScreen)d.Screen).Picture.Single().Height) > 300);

        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("DUPLICATE 2");
        await UntilAsync(() => printer.Paper.Pieces.Count == 2);
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Tables ==");
    }

    [Fact]
    public async Task Without_a_printer_it_can_be_seen_and_nothing_counts_as_a_copy_until_there_is_one()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("No printer is linked to this computer.");
        await cashier.SeesAsync("This is not a tax invoice");
        Assert.NotEmpty(await cashier.LookAsync(d => ((IPictureScreen)d.Screen).Picture));
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("! No printer is linked");
        Assert.DoesNotContain("DUPLICATE", await cashier.ReadAsync(), StringComparison.Ordinal);

        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC").DeviceId;
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", false)]));
        await cashier.PressAsync(DeskKey.F5);
        await UntilAsync(() => printer.Paper.Pieces.Count == 1);
    }

    [Fact]
    public async Task The_change_is_shown_at_once_and_the_tax_number_when_it_comes()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Delay = TimeSpan.FromSeconds(1);
        await using var node = await Cashier.OpenRestaurantAsync(service.Address);
        await using var cashier = await PayTests.OpenBillAsync(node, "naan");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("50");
        await cashier.PressWithoutWaitingAsync(DeskKey.Enter);
        await cashier.SeesAsync("Waiting for the tax number…");
        await cashier.SeesAsync("Change Rs 3.60");
        await cashier.SeesAsync("9000052011142444901");
    }

    [Fact]
    public async Task Nobody_waits_longer_than_five_seconds_and_a_late_number_is_still_added()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Delay = TimeSpan.FromSeconds(6);
        await using var node = await Cashier.OpenRestaurantAsync(service.Address);
        using var line = new BadLine();
        var times = new ConcurrentDictionary<string, long>();
        line.Before = path =>
        {
            times.TryAdd(path.Split('/')[^1], Stopwatch.GetTimestamp());
            return Task.CompletedTask;
        };
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.PressWithoutWaitingAsync(DeskKey.Enter);
        await cashier.SeesAsync("Waiting for the tax number…");
        var started = Stopwatch.GetTimestamp();
        await cashier.SeesAsync("Tax number not received yet");
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(5));

        // On a slow computer, saving and drawing need the rest of the five seconds.
        Assert.InRange(Stopwatch.GetElapsedTime(times["ReadTaxResult"], times["IssueReceipt"]), TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(4.4));
        await cashier.SeesAsync("9000052011142444901");
        Assert.DoesNotContain("DUPLICATE", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_receipt_that_failed_is_given_out_when_someone_asks_again()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        line.Before = path => path.EndsWith("IssueReceipt", StringComparison.Ordinal) ? Task.FromException(new HttpRequestException("No network.")) : Task.CompletedTask;
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("The payment is saved. Press Print to get the receipt.");
        line.Before = null;
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.DoesNotContain("DUPLICATE", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    private static async Task UntilAsync(Func<bool> isTrue)
    {
        for (var i = 0; i < 400 && !isTrue(); i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.True(isTrue());
    }
}
