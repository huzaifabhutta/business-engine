using App.Desk.Parts;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Devices;
using Engine.Contracts.Sales;

namespace App.Desk.Tests;

/// <summary>Finding a receipt again, printing it once more, and paying something back.</summary>
public sealed class SalesTests
{
    [Fact]
    public async Task A_receipt_is_found_by_its_number_its_table_its_amount_and_what_was_sold()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("No paid orders on this day.");
        await PayAsync(cashier, "4", DeskKey.F5, "karahi chicken");
        await PayAsync(cashier, "5", DeskKey.F6, "roghni", "margarita");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("LHR-2-000002");
        Assert.Collection(
            await cashier.RowsAsync("Receipts"),
            r => Assert.Matches(@"^LHR-2-000002 · Table 5 · \d\d:\d\d · Sana · Card · Rs 399\.60$", r),
            r => Assert.Matches(@"^LHR-2-000001 · Table 4 · \d\d:\d\d · Sana · Cash · Rs 2,088$", r));

        // Its lines stand beside it.
        Assert.Equal(["1 · Roghni Naan · Rs 97.20", "1 · Mint Margarita · Rs 302.40"], await cashier.RowsAsync("Receipt"));
        foreach (var words in new[] { "000001", "table 4", "2088", "2,088", "karahi" })
        {
            await cashier.GoToAsync("Search receipts");
            await cashier.ReplaceAsync(words);
            await cashier.SeesAsync("Total Rs 2,088");
            Assert.Single(await cashier.RowsAsync("Receipts"));
        }

        await cashier.ReplaceAsync("biryani");
        await cashier.SeesAsync("No matching orders.");
        await cashier.PressInVainAsync(DeskKey.F5);
        await cashier.ReplaceAsync("sana");
        Assert.Equal(2, (await cashier.RowsAsync("Receipts")).Length);
    }

    [Fact]
    public async Task A_second_print_is_a_copy_and_leads_back_to_the_same_receipt()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await PayAsync(cashier, "4", DeskKey.F5, "karahi chicken");
        await PayAsync(cashier, "5", DeskKey.F6, "roghni");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("LHR-2-000001");
        await cashier.ClickAsync("Receipts", "LHR-2-000001");
        await cashier.SeesAsync("Total Rs 2,088");

        // Without a printer nobody gets a copy, so none is counted.
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("! No printer is linked to this computer.");
        await cashier.SeesAsync("== Receipts ==");
        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC").DeviceId;
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", false)]));
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.SeesAsync("DUPLICATE 2");
        await cashier.SeesAsync("Receipt sent to printer Till.");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipts ==");
        await cashier.SeesAsync("Total Rs 2,088");
    }

    [Fact]
    public async Task A_refund_needs_a_manager_and_pays_back_exactly_what_was_paid()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await PayAsync(cashier, "4", DeskKey.F5, "karahi chicken", "roghni", "roghni");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("LHR-2-000001");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("== Select items to refund: LHR-2-000001 ==");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.ChooseAsync("Roghni Naan");
        await cashier.PressAsync(DeskKey.Space, DeskKey.Plus, DeskKey.Plus, DeskKey.Minus);
        await cashier.SeesAsync("Refund amount Rs 104.40");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Reason");
        await cashier.TypeAsync("Burnt");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Refund ==");
        await cashier.GoToAsync("PIN");
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Cash to return Rs 104.40");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipts ==");
        await cashier.SeesAsync("1 refunded");
        var sales = await node.Counter.AskAsync(new ListSales(null));
        Assert.Equal((DocumentKind.CreditNote, 104.40m), (sales[0].Kind, sales[0].Total));
        Assert.Equal([new(PaymentMethod.Cash, 104.40m, null)], sales[0].Payments);

        // A credit note cannot be paid back again. The rest of the sale can.
        await cashier.ClickAsync("Receipts", sales[0].InvoiceNumber);
        await cashier.PressInVainAsync(DeskKey.F8);
        await cashier.ClickAsync("Receipts", "LHR-2-000001");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("Roghni Naan · maximum 1");
    }

    [Fact]
    public async Task Only_a_manager_looks_at_another_day()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await PayAsync(cashier, "4", DeskKey.F5, "roghni");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("LHR-2-000001");
        await cashier.DoesNotSeeAsync("Leave empty for today.");
        await cashier.PressAsync(DeskKey.F11);
        await cashier.SignInAsync("Hamza", Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("LHR-2-000001");
        await cashier.GoToAsync("Day");
        await cashier.TypeAsync("1-1-20");
        await cashier.SeesAsync("No paid orders on this day.");
        await cashier.TypeAsync("20");
        await cashier.SeesAsync("No paid orders on this day.");
        await cashier.ReplaceAsync(string.Empty);
        await cashier.SeesAsync("LHR-2-000001");
    }

    private static async Task PayAsync(Cashier cashier, string table, DeskKey mode, params string[] dishes)
    {
        await cashier.OpenTableAsync(table);
        foreach (var dish in dishes)
        {
            await cashier.AddAsync(dish);
            if (dish.StartsWith("karahi", StringComparison.Ordinal)) await cashier.PressAsync(DeskKey.Right, DeskKey.Enter);
        }

        await cashier.PressAsync(DeskKey.F5, DeskKey.F6, mode, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Tables ==");
    }
}
