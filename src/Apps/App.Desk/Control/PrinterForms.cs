using App.Desk.Parts;
using App.Printing;
using App.Site.Printing;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>Connects, changes, removes and tests printers.</summary>
/// <param name="desk">The app.</param>
/// <param name="changed">Shows afterwards how it is.</param>
internal sealed class PrinterForms(Desk desk, Func<Task> changed)
{
    private const int LongestName = 40;

    /// <summary>The usual one first.</summary>
    private static readonly string[] Papers = [PaperSize.Wide.Name, PaperSize.Narrow.Name];

    /// <summary>Connects a printer.</summary>
    /// <param name="found">The printer that was found, or null for one whose address somebody types.</param>
    public Task ConnectAsync(FoundPrinter? found) => OpenAsync(found, null, null);

    /// <summary>Changes a printer that is connected.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="hint">Why it is changed, if somebody has to know.</param>
    public Task ChangeAsync(string name, string? hint = null) => OpenAsync(null, name, hint);

    /// <summary>Prints a page and asks what came out.</summary>
    /// <param name="name">The name of the printer.</param>
    public async Task TestAsync(string name)
    {
        await desk.Client.SendAsync(new PrintTestPage(name), desk.Session).ConfigureAwait(true);
        new TestPageForm(desk, name, () => ChangeAsync(name, desk.Words["printers.cut-help"])).Open();
        await changed().ConfigureAwait(true);
    }

    private async Task OpenAsync(FoundPrinter? found, string? known, string? hint)
    {
        var all = await desk.Client.AskAsync(new ReadPrinters(), desk.Session).ConfigureAwait(true);
        var devices = await desk.Client.AskAsync(new ListDevices(), desk.Session).ConfigureAwait(true);
        var places = await desk.ReadDestinationsAsync().ConfigureAwait(true);
        var printer = known is null ? null : all.Printers.FirstOrDefault(p => p.Name == known);
        if (known is not null && printer is null)
        {
            // Somebody else removed it a moment ago.
            await changed().ConfigureAwait(true);
            return;
        }

        var name = new TextPart(desk.Words["name"], printer?.Name ?? Suggest(found, all)) { Hint = desk.Words["printers.name-hint"], Longest = LongestName };
        var isTyped = found is null && printer?.Address.StartsWith(PrinterWords.Local, StringComparison.Ordinal) != true;
        var address = new TextPart(desk.Words["printers.address"], printer?.Address ?? found?.Address ?? string.Empty) { Hint = desk.Words["printers.address-hint"], IsLeftToRight = true };
        var paper = new ListPart(desk.Words["printers.paper"]) { Shape = ListShape.Tabs };
        paper.Fill(Papers.Select(p => new Row(desk.Words[$"paper.{p}"]) { Subject = p }));
        paper.Choose(r => Equals(r.Subject, printer?.Paper));
        var uses = new PrinterUses(desk, printer?.Name, all, devices, places);
        var title = printer?.Name ?? (found is null ? desk.Words["printers.type-address"] : desk.Words["printers.connect-name", ("name", found.Name ?? found.Address)]);
        var form = new DeskForm(title, [.. isTyped && printer is null ? [address] : Array.Empty<Part>(), name, .. isTyped && printer is not null ? [address] : Array.Empty<Part>(), paper, uses.Part]);
        if (hint is not null) form.Say(new Fact(string.Empty, hint, FactKind.Warning));
        form.Do = printer is null
            ? [new(desk.Words["printers.connect-test"], DeskKey.Enter, ConnectNowAsync, IsComplete) { IsMain = true }]
            :
            [
                new(desk.Words["remove"], DeskKey.F7, () => AskToRemoveAsync(form, printer.Name)) { IsDanger = true },
                new(desk.Words["save"], DeskKey.Enter, SaveNowAsync, IsComplete) { IsMain = true },
            ];
        (name.Typed, address.Typed) = (form.Update, form.Update);
        desk.Open(form);

        bool IsComplete() => name.Trimmed.Length > 0 && address.Trimmed.Length > 0;

        LinkedPrinter Read() => new(name.Trimmed, address.Trimmed, (string)paper.Chosen!.Subject!);

        async Task SaveNowAsync()
        {
            await SaveAsync(printer?.Name, Read(), uses).ConfigureAwait(true);
            desk.Close(form);
            desk.Say(desk.Words["saved"]);
            await changed().ConfigureAwait(true);
        }

        async Task ConnectNowAsync()
        {
            var next = Read();
            await SaveAsync(null, next, uses).ConfigureAwait(true);

            // It is connected now, also if the test page cannot be sent.
            desk.Close(form);
            await TestAsync(next.Name).ConfigureAwait(true);
        }
    }

    private Task AskToRemoveAsync(DeskScreen before, string name)
    {
        var form = new DeskForm(desk.Words["printers.remove-ask", ("name", name)]);
        form.Say(new Fact(string.Empty, desk.Words["printers.remove-hint"]));
        form.Do = [new(desk.Words["remove"], DeskKey.Enter, RemoveAsync) { IsMain = true, IsDanger = true }];
        desk.Open(form);
        return Task.CompletedTask;

        async Task RemoveAsync()
        {
            await SaveAsync(name, null, null).ConfigureAwait(true);
            desk.Close(form);
            desk.Close(before);
            desk.Say(desk.Words["saved"]);
            await changed().ConfigureAwait(true);
        }
    }

    /// <summary>Read again, because someone else may have changed another printer while this form was open.</summary>
    private async Task SaveAsync(string? before, LinkedPrinter? next, PrinterUses? uses)
    {
        var all = await desk.Client.AskAsync(new ReadPrinters(), desk.Session).ConfigureAwait(true);
        var printers = all.Printers.Select(p => new LinkedPrinter(p.Name, p.Address, p.Paper)).ToList();
        var index = printers.FindIndex(p => p.Name == before);
        if (index >= 0) printers.RemoveAt(index);
        if (next is not null) printers.Insert(index >= 0 ? index : printers.Count, next);
        var destinations = all.Destinations.Where(d => d.Printer != before && uses?.Destinations.Contains(d.Destination) != true);
        var stations = all.Stations.Where(s => s.Printer != before && uses?.Stations.ContainsKey(s.DeviceId) != true);
        await desk.Client.SendAsync(
            new SavePrinters(
                printers,
                [.. destinations, .. next is null || uses is null ? [] : uses.Destinations.Select(d => new DestinationChoice(d, next.Name))],
                [.. stations, .. next is null || uses is null ? [] : uses.Stations.Select(s => new StationLink(s.Key, next.Name, s.Value))]),
            desk.Session).ConfigureAwait(true);
    }

    /// <summary>The name that Windows has is long, but better than none. A printer in the network gets a number.</summary>
    private string Suggest(FoundPrinter? found, PrinterList all)
    {
        if (found?.Name is { } name) return name.Length > LongestName ? name[..LongestName].Trim() : name;
        var number = all.Printers.Count + 1;
        while (all.Printers.Any(p => p.Name == Numbered())) number++;
        return Numbered();

        string Numbered() => desk.Words["printers.numbered", ("number", number)];
    }
}
