using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Reports;
using Microsoft.Playwright;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class PrinterScreenTests(Browser browser)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task A_manager_sets_up_printers_and_then_orders_and_receipts_come_out_there(int width, int height)
    {
        await using var kitchen = new SimulatedPrinter();
        await using var counter = new SimulatedPrinter();
        await using var node = await OpenAsync();
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, width, height, station: "2");
        await manager.Page.EvaluateAsync("() => { window.printed = 0; window.print = () => { window.printed++; }; }");
        await manager.GoToAsync("Settings");
        await manager.SeesAsync("receipts are printed from the browser");
        await AddPrinterAsync(manager, "Kitchen", "somewhere else");
        await manager.SeesAsync("This is not a printer address.");
        await manager.FillAsync("Address", $"127.0.0.1:{kitchen.Port}");
        await manager.PictureAsync($"printers-1-new-{width}");
        await manager.PressExactlyAsync("Save");
        await manager.SeesAsync("Order tickets");
        await AddPrinterAsync(manager, "Till", $"127.0.0.1:{counter.Port}", "58 mm");
        await manager.PressExactlyAsync("Save");
        await Assertions.Expect(manager.Page.Locator(".printers .row")).ToHaveCountAsync(2);

        await manager.Page.Locator(".printers .row").First.GetByRole(AriaRole.Button, new() { Name = "Print test page" }).ClickAsync();
        await UntilAsync(() => kitchen.Paper.Pieces.Count == 1);
        await SaveAsync(manager, () => manager.Page.GetByLabel("Main kitchen").SelectOptionAsync("Kitchen"));
        await SaveAsync(manager, () => manager.Page.GetByLabel("Tablet 1").SelectOptionAsync("Till"));
        await SaveAsync(manager, () => manager.Page.GetByLabel("The cash drawer of this device").CheckAsync());
        await manager.PictureAsync($"printers-2-linked-{width}");
        await Readable.CheckBothAsync(manager, "printers");
        await Assertions.Expect(manager.Page.GetByLabel("Bar with a screen")).ToHaveCountAsync(0);

        // An order somewhere else must not close a list that is open. The next change of a kitchen draws it again.
        await using (var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin))
        {
            await Assertions.Expect(manager.Page.GetByLabel("Tablet 2")).ToBeVisibleAsync();
            await manager.Page.GetByLabel("Main kitchen").EvaluateAsync("list => { list.dataset.open = 'yes'; }");
            await waiter.PressTableAsync("6");
            await waiter.PressAsync("Chicken Karahi");
            await waiter.ChooseAsync("Full");
            await waiter.PressAsync("Add");
            await waiter.PressAsync("Send order");
            await UntilAsync(() => kitchen.Paper.Pieces.Count == 2);
            await manager.Page.WaitForTimeoutAsync(300);
        }

        await Assertions.Expect(manager.Page.Locator("[data-open]")).ToHaveCountAsync(1);
        await node.Node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Tandoor", 3, false, true, true, [])));
        await Assertions.Expect(manager.Page.GetByLabel("Tandoor")).ToBeVisibleAsync();
        Assert.True(await manager.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page')].every(e => e.scrollWidth <= e.clientWidth)"), "The page is wider than the device.");
        var saved = await node.Node.Counter.AskAsync(new ReadPrinters());
        Assert.Equal([new DestinationChoice("Main kitchen", "Kitchen")], saved.Destinations);
        Assert.Equal(("Till", true), (saved.Stations.Single().Printer, saved.Stations.Single().HasDrawer));
        if (width < 800) return;

        // A guest orders and pays. Nobody touches the print window of the browser.
        await manager.GoToAsync("Tables");
        await manager.PressTableAsync("4");
        await manager.PressAsync("Chicken Karahi");
        await manager.ChooseAsync("Full");
        await manager.PressAsync("Add");
        await manager.PressAsync("Send order");
        await UntilAsync(() => kitchen.Paper.Pieces.Count == 3);
        await manager.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(manager).First.ClickAsync();
        await manager.PressAsync("Charge Rs 2,088");
        await Assertions.Expect(PayScreenTests.Receipt(manager)).ToBeVisibleAsync();
        await UntilAsync(() => counter.Paper.Pieces.Count == 1);
        Assert.Equal(2, counter.Paper.DrawerPulses);
        await manager.PressExactlyAsync("Print");
        await Assertions.Expect(PayScreenTests.Receipt(manager)).ToContainTextAsync("DUPLICATE 2");
        await UntilAsync(() => counter.Paper.Pieces.Count == 2);
        Assert.Equal(0, await manager.Page.EvaluateAsync<int>("() => window.printed"));

        await manager.GoToAsync("Cash drawer");
        await manager.PressExactlyAsync("Open drawer");
        await manager.FillAsync("Reason", "Change for a guest");
        await manager.PictureAsync("printers-3-drawer");
        await manager.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Open drawer" }).ClickAsync();
        await UntilAsync(() => counter.Paper.DrawerPulses == 4);
        var exceptions = await node.Node.Counter.AskAsync(new RunReport("Exceptions", [node.Node.Site], new DateOnly(2020, 1, 1), new DateOnly(2099, 1, 1)));
        Assert.Contains(exceptions.Rows, r => string.Join(" ", r).Contains("DrawerOpened", StringComparison.Ordinal));

        // Another name keeps what was linked, and without the printer the links are gone too.
        await manager.GoToAsync("Settings");
        await manager.Page.Locator(".printers .row").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
        await manager.FillAsync("Name", "Counter");
        await manager.PressExactlyAsync("Save");
        await Assertions.Expect(manager.Page.GetByLabel("Tablet 1")).ToHaveValueAsync("Counter");
        await manager.Page.Locator(".printers .row").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
        await manager.PressExactlyAsync("Remove");
        await Assertions.Expect(manager.Page.Locator(".printers .row")).ToHaveCountAsync(1);
        await Assertions.Expect(manager.Page.GetByLabel("Tablet 1")).ToHaveValueAsync(string.Empty);
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Everyone_sees_which_printer_needs_help_until_it_works_again(int width, int height)
    {
        await using var printer = new SimulatedPrinter { PaperLeft = 0 };
        await using var node = await OpenAsync();
        await node.Node.Counter.SendAsync(new SavePrinters([new("Kitchen", $"127.0.0.1:{printer.Port}", "80mm")], [new("Main kitchen", "Kitchen")], []));
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        var line = waiter.Page.Locator(".printer-state", new() { HasText = "Kitchen" });
        await Assertions.Expect(line).ToHaveCountAsync(0);

        await node.Node.Counter.SendAsync(new PrintTestPage("Kitchen"));
        await Assertions.Expect(line).ToContainTextAsync("Kitchen: out of paper", new() { Timeout = 15_000 });
        await line.ClickAsync();
        await waiter.SeesAsync("Insert a new roll.");
        await waiter.PictureAsync($"printers-4-help-{width}");
        await waiter.Page.Keyboard.PressAsync("Escape");
        await waiter.PressExactlyAsync("اردو");
        await Assertions.Expect(waiter.Page.Locator(".printer-state", new() { HasText = "کاغذ ختم" })).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await waiter.PictureAsync($"printers-5-help-urdu-{width}");

        printer.PaperLeft = int.MaxValue;
        await Assertions.Expect(waiter.Page.Locator(".printer-state")).ToBeHiddenAsync(new() { Timeout = 15_000 });
        Assert.Single(printer.Paper.Pieces);
    }

    [Fact]
    public async Task The_printers_can_be_set_up_in_urdu()
    {
        await using var node = await OpenAsync();
        await node.Node.Counter.SendAsync(new SavePrinters([new("کچن", "192.168.1.50", "80mm")], [new("Main kitchen", "کچن")], []));
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, 820, 1180);
        await manager.PressExactlyAsync("اردو");
        await manager.GoToAsync("ترتیبات");
        await manager.SeesAsync("پرنٹر شامل کریں");
        await Assertions.Expect(manager.Page.GetByLabel("Main kitchen")).ToHaveValueAsync("کچن");
        await manager.PictureAsync("printers-6-urdu");
    }

    /// <summary>A restaurant whose kitchen gets its orders on paper.</summary>
    private async Task<RestaurantNode> OpenAsync()
    {
        var node = await RestaurantNode.OpenAsync(browser);
        var groups = (await node.Node.Counter.AskAsync(new ReadMenu())).Groups;
        await node.Node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, false, true, true, [.. groups.Select(g => g.GroupId)])));
        await node.Node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Bar with a screen", 2, true, false, true, [])));
        return node;
    }

    [Fact]
    public async Task A_printer_that_is_connected_by_usb_is_chosen_from_a_list_and_needs_no_address()
    {
        const string Usb = "EPSON TM-T20III Receipt";
        var spooler = new SimulatedSpooler(Usb);
        await using var node = await OpenAsync();
        node.Node.Change = options => options with { Spooler = spooler, Modules = [new RestaurantModule()] };
        await node.Node.RestartAsync();
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await manager.GoToAsync("Settings");
        await manager.PressAsync("Add printer");
        await manager.FillAsync("Name", "Till");
        await manager.Page.GetByLabel("Connection").SelectOptionAsync(Usb);
        await Assertions.Expect(manager.Page.GetByPlaceholder("192.168.1.50")).ToBeHiddenAsync();
        await manager.PictureAsync("printers-3-usb");
        await manager.PressExactlyAsync("Save");
        await Assertions.Expect(manager.Page.Locator(".printers .row")).ToContainTextAsync(Usb);
        await Assertions.Expect(manager.Page.Locator(".printers .row")).Not.ToContainTextAsync("local:");
        await manager.Page.Locator(".printers .row").GetByRole(AriaRole.Button, new() { Name = "Print test page" }).ClickAsync();
        await UntilAsync(() => spooler.Paper.Pieces.Count == 1);

        // The same printer is still chosen when someone changes only its paper.
        await manager.PressExactlyAsync("Edit");
        await Assertions.Expect(manager.Page.GetByLabel("Connection")).ToHaveValueAsync(Usb);
        await manager.Page.Locator("dialog select").Last.SelectOptionAsync("58 mm");
        await manager.PressExactlyAsync("Save");
        await Assertions.Expect(manager.Page.Locator(".printers .row")).ToContainTextAsync("58 mm");
        Assert.Equal(new PrinterStatus("Till", $"local:{Usb}", "58mm", null), (await node.Node.Counter.AskAsync(new ReadPrinters())).Printers.Single());
    }

    private static async Task AddPrinterAsync(Tablet tablet, string name, string address, string? paper = null)
    {
        await tablet.PressExactlyAsync("Add printer");
        await tablet.FillAsync("Name", name);
        await tablet.FillAsync("Address", address);
        if (paper is not null) await tablet.Page.Locator("dialog select").SelectOptionAsync(new SelectOptionValue { Label = paper });
        if (address.Contains(' ', StringComparison.Ordinal)) await tablet.PressExactlyAsync("Save");
    }

    private static async Task SaveAsync(Tablet tablet, Func<Task> change)
    {
        var saved = tablet.Page.WaitForResponseAsync(r => r.Url.EndsWith("/v1/queries/ListDevices", StringComparison.Ordinal));
        await change();
        await saved;
    }

    private static async Task UntilAsync(Func<bool> isTrue)
    {
        for (var i = 0; !isTrue(); i++)
        {
            Assert.True(i < 1_000, "Nothing came out.");
            await Task.Delay(10, Cancel);
        }
    }
}
