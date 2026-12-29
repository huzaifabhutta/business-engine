using App.Printing;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Jobs;

namespace App.Site.Tests.Printing;

public sealed class PrinterSettingsTests
{
    private static readonly SavePrinters Example = new(
        [new("Kitchen", "192.168.1.50", "80mm"), new("Counter", "192.168.1.51:9100", "58mm")], [new("Main kitchen", "Kitchen")], [new(Guid.NewGuid(), "Counter", true)]);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_manager_links_printers_and_everyone_sees_them_but_staff_cannot_change_them()
    {
        await using var node = await PrintingNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(Example)).Code);
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new PrintTestPage("Kitchen"))).Code);
        Assert.Empty((await tablet.AskAsync(new ReadPrinters())).Printers);

        await node.Counter.SendAsync(Example);
        await node.RestartAsync();
        var seen = await tablet.AskAsync(new ReadPrinters());
        Assert.Equal([new("Kitchen", "192.168.1.50", "80mm", null), new PrinterStatus("Counter", "192.168.1.51:9100", "58mm", null)], seen.Printers);
        Assert.Equal((Example.Destinations.Single(), Example.Stations.Single()), (seen.Destinations.Single(), seen.Stations.Single()));
        Assert.NotNull(await node.ReadTextAsync("SELECT action FROM audit_entries WHERE action = 'printers.saved'"));
    }

    public static TheoryData<string, SavePrinters> Mistakes { get; } = new()
    {
        { "printer.name-invalid", Example with { Printers = [new(" ", "192.168.1.50", "80mm")] } },
        { "printer.name-invalid", Example with { Printers = [new(new string('x', 41), "192.168.1.50", "80mm")] } },
        { "printer.address-invalid", Example with { Printers = [new("K", "", "80mm")] } },
        { "printer.address-invalid", Example with { Printers = [new("K", "192.168.1.50:0", "80mm")] } },
        { "printer.address-invalid", Example with { Printers = [new("K", "http://192.168.1.50", "80mm")] } },
        { "printer.address-invalid", Example with { Printers = [new("K", "the kitchen", "80mm")] } },
        { "printer.address-invalid", Example with { Printers = [new("K", "local:EPSON TM-T20III Receipt", "80mm")] } },
        { "printer.paper-unknown", Example with { Printers = [new("K", "192.168.1.50", "76mm")] } },
        { "printer.paper-unknown", Example with { Printers = [new("K", "192.168.1.50", "A4")] } },
        { "printer.name-used", Example with { Printers = [new("K", "192.168.1.50", "80mm"), new("k", "192.168.1.51", "80mm")] } },
        { "printer.address-used", Example with { Printers = [new("K", "192.168.1.50", "80mm"), new("B", "192.168.1.50:9100", "80mm")] } },
        { "printer.unknown", Example with { Destinations = [new("Bar", "Bar")] } },
        { "printer.unknown", Example with { Stations = [new(Guid.NewGuid(), "Bar", false)] } },
        { "printer.link-repeated", Example with { Destinations = [new("Bar", "Kitchen"), new("Bar", "Counter")] } },
        { "printer.link-repeated", Example with { Stations = [new(Guid.Empty, "Kitchen", false), new(Guid.Empty, "Counter", false)] } },
    };

    [Fact]
    public async Task Printers_that_cannot_work_are_refused_and_the_others_stay()
    {
        await using var node = await PrintingNode.OpenAsync();
        await node.Counter.SendAsync(Example);
        foreach (var (code, mistake) in Mistakes.Select(m => m.Data)) Assert.Equal(code, (await node.Counter.RefusalAsync(mistake)).Code);
        Assert.Equal(2, (await node.Counter.AskAsync(new ReadPrinters())).Printers.Count);
    }

    [Fact]
    public async Task A_printer_without_an_address_is_chosen_by_its_name_and_prints_what_waits_when_it_is_back()
    {
        const string Name = "EPSON TM-T20III Receipt";
        var spooler = new SimulatedSpooler(Name) { Problem = PrinterProblem.NoPaper };
        await using var node = await PrintingNode.OpenAsync(spooler: spooler);
        var tablet = await node.AddTabletAsync();
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new ListLocalPrinters())).Code);
        Assert.Equal([Name, "Microsoft Print to PDF"], await node.Counter.AskAsync(new ListLocalPrinters()));
        Assert.Equal("printer.address-invalid", (await node.Counter.RefusalAsync(new SavePrinters([new("Till", "local: ", "80mm")], [], []))).Code);
        Assert.Equal("printer.address-used", (await node.Counter.RefusalAsync(new SavePrinters([new("A", $"local:{Name}", "80mm"), new("B", $"local:{Name}", "80mm")], [], []))).Code);

        await node.Counter.SendAsync(new SavePrinters([new("Till", $"local:{Name}", "80mm")], [new("Kitchen", "Till")], [node.Receipts("Till")]));
        await node.OrderAsync("Kitchen", "Table 1");
        await PrintingNode.UntilAsync(() => node.Node.Printing!.Problems.Count == 1, "It needs no paper?");
        Assert.Equal((0, 0), (spooler.Waiting, spooler.Paper.Pieces.Count));
        spooler.Problem = null;
        await node.UntilNothingWaitsAsync();
        await node.SellAsync();
        Assert.Single(spooler.Paper.Pieces);
        Assert.Empty((await node.Counter.AskAsync(new ListWaitingJobs(null))));
    }

    [Fact]
    public async Task Another_printer_for_the_same_destination_takes_over_what_waits_but_not_what_is_older_than_the_first()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        await node.OrderAsync("Kitchen", "Before any printer");
        await node.Counter.SendAsync(new SavePrinters([new("Old", "127.0.0.1:9", "80mm")], [new("Kitchen", "Old")], []));
        await node.OrderAsync("Kitchen", "Waits");
        await PrintingNode.UntilAsync(() => node.Node.Printing!.Problems.Count == 1, "The old one works?");
        Assert.Equal(PrinterProblem.Off, (await node.Counter.AskAsync(new ReadPrinters())).Printers.Single().Problem);

        await node.Counter.SendAsync(new SavePrinters([new("New", $"127.0.0.1:{printer.Port}", "80mm")], [new("Kitchen", "New")], []));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "The new one prints nothing.");
        await Task.Delay(200, Cancel);
        Assert.Single(printer.Paper.Pieces);
        Assert.Equal("Before any printer", (await node.Counter.AskAsync(new ListWaitingJobs(null))).Single().Content.Title);
        Assert.Null((await node.Counter.AskAsync(new ReadPrinters())).Printers.Single().Problem);
    }

    [Fact]
    public async Task A_test_page_comes_out_and_brings_back_what_was_given_up()
    {
        var printer = new LoosePrinter();
        await using var node = await PrintingNode.OpenAsync(connect: (_, _) => printer);
        await node.Counter.SendAsync(new SavePrinters([new("K", "127.0.0.1", "58mm")], [new("Kitchen", "K")], []));
        Assert.Equal("printer.unknown", (await node.Counter.RefusalAsync(new PrintTestPage("Bar"))).Code);
        await node.OrderAsync("Kitchen", "Table 1");
        await PrintingNode.UntilAsync(() => printer.Pages.Count == 3, "It was not tried.");
        await Task.Delay(200, Cancel);

        // Another order comes out, but the one that was given up still needs somebody.
        printer.Works = true;
        await node.OrderAsync("Kitchen", "Table 2");
        await PrintingNode.UntilAsync(() => printer.Pages.Count == 4, "The next order did not come out.");
        await Task.Delay(200, Cancel);
        Assert.Equal(PrinterProblem.Interrupted, (await node.Counter.AskAsync(new ReadPrinters())).Printers.Single().Problem);

        await node.Counter.SendAsync(new PrintTestPage("K"));
        await node.UntilNothingWaitsAsync();
        Assert.Equal(6, printer.Pages.Count);
        Assert.Equal(384, printer.Pages[4].Width);
        PrintingNode.AssertPicture([printer.Pages[2]], printer.Pages[5]);
        Assert.Null((await node.Counter.AskAsync(new ReadPrinters())).Printers.Single().Problem);
    }

    private sealed class LoosePrinter : IPrinter
    {
        public List<DotImage> Pages { get; } = [];

        public bool Works { get; set; }

        public async Task<PrintResult> PrintAsync(
            IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel)
        {
            await beforeStart(cancel);
            Pages.AddRange(pages);
            return Works ? new PrintResult(PrintOutcome.Printed, null) : new PrintResult(PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted);
        }
    }
}
