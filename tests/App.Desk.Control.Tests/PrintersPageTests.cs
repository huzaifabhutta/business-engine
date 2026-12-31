using System.Collections.Concurrent;
using App.Desk.Parts;
using App.Desk.Start;
using App.Desk.Tests;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site;
using App.Site.Printing;
using App.Site.Tests;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;

namespace App.Desk.Control.Tests;

/// <summary>The page of the control panel where printers are found and connected.</summary>
public sealed class PrintersPageTests : IDisposable
{
    private const string Usb = "EPSON TM-T20III Receipt";
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("devices-");
    private readonly SimulatedSpooler _spooler = new(Usb);
    private readonly ConcurrentQueue<string> _answering = new(["192.168.1.60"]);
    private int _searches;

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task A_technician_connects_a_printer_that_was_found_and_its_test_page_comes_out()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SaveStaffMember(node.Staff[StaffRole.Technician], "Usman", StaffRole.Technician));
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Technician], new SecretText(Cashier.StaffPin)));
        await using var technician = await OpenTabAsync(node, "Usman");
        await technician.SeesAsync("Printers found: 2");
        await technician.SeesAsync($"Found, not connected yet · {Usb} · On this computer");
        await technician.SeesAsync("Found, not connected yet · 192.168.1.60 · On the network");

        await technician.ClickAsync("Printers", Usb, "Connect");
        await technician.SeesAsync($"== Connect {Usb} ==");
        await technician.ReplaceAsync("Till");
        await technician.GoToAsync("What it prints");

        // The first printer is meant for the counter. Only the kitchen that prints is offered, and not the one with a screen.
        await technician.SeesAsync("Order tickets · Main kitchen");
        Assert.DoesNotContain("Bar with a screen", await technician.ReadAsync(), StringComparison.Ordinal);
        await technician.ChooseAsync("Main kitchen");
        await technician.PressAsync(DeskKey.Space);
        await technician.ChooseAsync("The cash drawer of Counter");
        await technician.PressAsync(DeskKey.Space, DeskKey.Enter);
        await technician.SeesAsync("== Did the test page come out? ==");
        await UntilAsync(() => _spooler.Paper.Pieces.Count == 1);
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("Till is connected and works.");

        var saved = await node.Counter.AskAsync(new ReadPrinters());
        Assert.Equal([new PrinterStatus("Till", $"local:{Usb}", "80mm", null)], saved.Printers);
        Assert.Equal([new DestinationChoice("Main kitchen", "Till")], saved.Destinations);
        Assert.Equal([new StationLink(node.Counter.Device, "Till", true)], saved.Stations);
        await technician.SeesAsync($"Connected · Till · On this computer: {Usb} · 80 mm · Receipts: Counter · Main kitchen");
        await technician.DoesNotSeeAsync($"Found, not connected yet · {Usb}");
        await technician.SeesAsync("Printers found: 1");
    }

    [Fact]
    public async Task Each_answer_about_the_test_page_leads_to_what_helps()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"local:{Usb}", "80mm")], [], []));
        await using var manager = await OpenTabAsync(node, "Hamza");
        await manager.SeesAsync("Prints nothing yet.");
        _spooler.Problem = PrinterProblem.NoPaper;
        await manager.ClickAsync("Printers", "Till", "Print test page");

        // What the printer says itself needs no question.
        await manager.SeesAsync("Till: out of paper. Insert a new roll.");
        await manager.PressAsync(DeskKey.F6);
        await manager.SeesAsync("install the driver of its maker");
        await manager.PressAsync(DeskKey.F7);
        await manager.SeesAsync("does not understand ESC/POS");
        await manager.DoesNotSeeAsync("install the driver of its maker");
        _spooler.Problem = null;
        await UntilAsync(() => _spooler.Paper.Pieces.Count == 1);
        await manager.DoesNotSeeAsync("out of paper");
        await manager.PressAsync(DeskKey.F5);
        await UntilAsync(() => _spooler.Paper.Pieces.Count == 2);
        await manager.DoesNotSeeAsync("does not understand ESC/POS");

        await manager.PressAsync(DeskKey.F8);
        await manager.SeesAsync("== Till ==");
        await manager.SeesAsync("Select the other paper width");
        await manager.GoToAsync("Paper width");
        await manager.PressAsync(DeskKey.Right, DeskKey.Enter);
        await manager.SeesAsync("58 mm · Prints nothing yet.");
        Assert.Equal("58mm", (await node.Counter.AskAsync(new ReadPrinters())).Printers.Single().Paper);
    }

    [Fact]
    public async Task A_printer_that_was_not_found_is_connected_by_its_address_and_takes_work_over_from_another()
    {
        await using var node = await OpenNodeAsync();
        await using var printer = new SimulatedPrinter();
        await node.Counter.SendAsync(new SavePrinters(
            [new("Old", "192.168.1.50", "80mm")], [new("Main kitchen", "Old"), new("Garden", "Old")], [new(node.Counter.Device, "Old", true)]));
        await using var manager = await OpenTabAsync(node, "Hamza");
        await manager.SeesAsync("Connected · Old");
        await manager.PressAsync(DeskKey.F6);
        await manager.SeesAsync("== Enter an address ==");
        await manager.SeesAsync("Printer 2");
        await manager.PressInVainAsync(DeskKey.Enter);
        await manager.TypeAsync("the kitchen");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("! ");
        await manager.SeesAsync("== Enter an address ==");
        await manager.ReplaceAsync($"127.0.0.1:{printer.Port}");
        await manager.GoToAsync("What it prints");
        await manager.SeesAsync("Main kitchen · Now at Old");
        await manager.ChooseAsync("Main kitchen");
        await manager.PressAsync(DeskKey.Space, DeskKey.Enter);
        await manager.SeesAsync("== Did the test page come out? ==");
        await UntilAsync(() => printer.Paper.Pieces.Count == 1);

        // What the other printer does besides stays there.
        var saved = await node.Counter.AskAsync(new ReadPrinters());
        Assert.Equal([new("Garden", "Old"), new DestinationChoice("Main kitchen", "Printer 2")], saved.Destinations.OrderBy(d => d.Destination, StringComparer.Ordinal));
        Assert.Equal([new StationLink(node.Counter.Device, "Old", true)], saved.Stations);
    }

    [Fact]
    public async Task A_printer_is_renamed_with_everything_that_it_prints_and_removed_after_a_question()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters(
            [new("Kitchen", "192.168.1.60", "80mm"), new("Till", $"local:{Usb}", "80mm")], [new("Main kitchen", "Kitchen")], [new(node.Counter.Device, "Till", true)]));
        await using var manager = await OpenTabAsync(node, "Hamza");
        await manager.SeesAsync("No other printer found.");
        await manager.ClickAsync("Printers", "Kitchen", "Edit");
        await manager.SeesAsync("== Kitchen ==");
        await manager.ReplaceAsync("Karahi");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Connected · Karahi · On the network: 192.168.1.60 · 80 mm · Main kitchen");
        var renamed = await node.Counter.AskAsync(new ReadPrinters());
        Assert.Equal(["Karahi", "Till"], renamed.Printers.Select(p => p.Name));
        Assert.Equal([new DestinationChoice("Main kitchen", "Karahi")], renamed.Destinations);
        Assert.True(renamed.Stations.Single().HasDrawer);

        await manager.ClickAsync("Printers", "Karahi");
        await manager.PressAsync(DeskKey.F7);
        await manager.SeesAsync("== Remove Karahi? ==");
        await manager.PressAsync(DeskKey.Escape, DeskKey.F7, DeskKey.Enter);

        // It is a printer like any other again.
        await manager.SeesAsync("Found, not connected yet · 192.168.1.60");
        Assert.Null(await manager.LookAsync(d => d.Dialog));
        var left = await node.Counter.AskAsync(new ReadPrinters());
        Assert.Equal(("Till", 0, 1), (left.Printers.Single().Name, left.Destinations.Count, left.Stations.Count));
    }

    [Fact]
    public async Task The_search_begins_by_itself_and_finds_what_was_switched_on_later()
    {
        await using var node = await OpenNodeAsync();
        await using var manager = await OpenTabAsync(node, "Hamza");
        await manager.SeesAsync("Printers found: 2");
        Assert.Equal(1, _searches);
        _answering.Enqueue("192.168.1.61");
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync("Printers found: 3");
        await manager.SeesAsync("192.168.1.61 · On the network");
        Assert.Equal(2, _searches);
    }

    [Fact]
    public async Task The_pages_lead_everywhere_by_key_and_by_touch_and_escape_leads_back_to_the_first()
    {
        await using var node = await OpenNodeAsync();
        await using var manager = await OpenTabAsync(node, "Hamza");
        await manager.SeesAsync("Tax (SAMPLE)");
        const string Pages = "Pages of the control panel";
        Assert.Equal(["Overview", "Phones and tablets", "Printers", "Tax (SAMPLE)", "Backup", "Help"], (await manager.RowsAsync(Pages)).Select(r => r.Split(" · ")[0]));
        await manager.PressAsync(DeskKey.F7);
        await manager.SeesAsync("== SAMPLE connection ==");
        await manager.PressAsync(DeskKey.ControlH);
        await manager.SeesAsync("== Help ==");
        await manager.ClickAsync(Pages, "Printers");
        await manager.SeesAsync("== Printers ==");
        await manager.ClickAsync(Pages, "Printers");
        await manager.SeesAsync("== Printers ==");
        await manager.ClickAsync(Pages, "Backup");
        await manager.SeesAsync("== Backup ==");
        await manager.PressAsync(DeskKey.Escape);
        await manager.SeesAsync("== Control panel ==");

        // Who may not change printers does not see the page.
        await using var cashier = await OpenPanelAsync(node, "Sana");
        Assert.DoesNotContain("Printers", (await cashier.RowsAsync(Pages)).Select(r => r.Split(" · ")[0]));
        await cashier.PressInVainAsync(DeskKey.ControlP);
    }

    [Fact]
    public async Task Everything_about_printers_can_be_read_in_Urdu()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("کچن", "192.168.1.50", "80mm")], [new("Main kitchen", "کچن")], []));
        await using var manager = await OpenPanelAsync(node, "Hamza");
        await manager.PressAsync(DeskKey.F12, DeskKey.F10, DeskKey.ControlP);
        await manager.SeesAsync("== پرنٹر ==");
        await manager.SeesAsync("مل گئے، ابھی منسلک نہیں");
        await manager.SeesAsync("نیٹ ورک پر: \u2066192.168.1.50\u2069");
        await manager.PressAsync(DeskKey.F6);
        await manager.SeesAsync("== پتہ درج کریں ==");
        Assert.DoesNotMatch("[a-z]{4,} [a-z]{2,}", (await manager.ReadAsync()).Replace("Main kitchen", string.Empty, StringComparison.Ordinal).Replace(Usb, string.Empty, StringComparison.Ordinal));
    }

    private static async Task UntilAsync(Func<bool> isTrue)
    {
        for (var i = 0; !isTrue(); i++)
        {
            Assert.True(i < 800, "Nothing came out.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private async Task<Cashier> OpenTabAsync(TestNode node, string person)
    {
        var someone = await OpenPanelAsync(node, person);
        await someone.PressAsync(DeskKey.ControlP);
        await someone.SeesAsync("== Printers ==");
        await someone.SeesAsync("USB printer appears here");
        return someone;
    }

    private async Task<Cashier> OpenPanelAsync(TestNode node, string person)
    {
        var site = new OwnSite(new SiteNodeOptions(_folder.FullName) { Address = node.Node.Address.ToString() }, new FakeService());
        var someone = await Cashier.StartAsync(site.Address, change: options => options with { Prepare = site.StartAsync, Control = site, HoldsSite = () => site.IsInside });
        await someone.SeesAsync("Device name");
        await someone.TypeAsync($"PC of {person}");
        await someone.PressAsync(DeskKey.Enter);
        await someone.SeesAsync("Waiting for approval");
        await Cashier.ApproveAsync(node);
        await someone.SignInAsync(person, Cashier.StaffPin);
        await someone.PressAsync(DeskKey.F10);
        await someone.SeesAsync("== Control panel ==");
        return someone;
    }

    private async Task<TestNode> OpenNodeAsync()
    {
        var node = await Cashier.OpenRestaurantAsync();
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, false, true, true, [])));
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Bar with a screen", 2, true, false, true, [])));
        node.Change = options => options with
        {
            Spooler = _spooler,
            ReadNetworks = () =>
            {
                Interlocked.Increment(ref _searches);
                return ["192.168.1.20"];
            },
            TryPrinter = (address, _) => Task.FromResult(_answering.Contains($"{address}")),
            PrintTimes = new PrintTimes { Retry = TimeSpan.FromMilliseconds(50), Stop = TimeSpan.FromMilliseconds(300) },
        };
        await node.RestartAsync(null, new RestaurantModule());
        return node;
    }
}
