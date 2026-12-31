using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Printing;

namespace App.Desk.Control;

/// <summary>The page of the control panel with the printers that are connected, and those that could be.</summary>
internal sealed class PrintersScreen : ControlScreen
{
    private readonly ListPart _list;
    private readonly PrinterForms _forms;
    private IReadOnlyList<FoundPrinter> _found = [];
    private PrinterList? _printers;
    private bool _isSearching;
    private bool _hasSearched;
    private bool _isSilent;
    private int _asked;
    private int _answered;

    public PrintersScreen(ControlWork work)
        : base(work, ControlPage.Printers)
    {
        _forms = new PrinterForms(Desk, ChangedAsync);
        _list = new ListPart(Words["printers"], row => OpenAsync(row.Subject)) { Shape = ListShape.Wide, Take = (row, choice) => TakeAsync(row.Subject, choice.Subject) };
    }

    public override IReadOnlyList<Fact> Facts =>
    [
        .. _isSilent ? [new(string.Empty, Words["offline"], FactKind.Warning)] : Array.Empty<Fact>(),
        new(string.Empty, !IsKnown ? Words["printers.searching"] : Unconnected.Count() is > 0 and var count ? Words["printers.found-count", ("count", count)] : Words["printers.found-none"]),
        new(string.Empty, Words["printers.usb-hint"], FactKind.Hint),
    ];

    protected override IReadOnlyList<Part> Main => _printers is null ? [] : [_list];

    protected override IReadOnlyList<DeskAction> Own =>
    [
        new(Words["printers.type-address"], DeskKey.F6, () => _forms.ConnectAsync(null), () => _printers is not null),
        new(Words["printers.search"], DeskKey.F5, SearchAsync, () => !_isSearching) { IsMain = true },
    ];

    /// <summary>Whether the page can say what was found. Before the first answer, it would say that there is nothing.</summary>
    private bool IsKnown => _hasSearched && !_isSearching && (_printers is not null || _isSilent);

    /// <summary>A printer that was connected since the search is no news any more.</summary>
    private IEnumerable<FoundPrinter> Unconnected => _found.Where(f => _printers?.Printers.Any(p => p.Address == f.Address) != true);

    internal override async Task OpenAsync()
    {
        await base.OpenAsync().ConfigureAwait(true);
        Desk.Follow(FirstSearchAsync());
    }

    protected override async Task ReadAsync()
    {
        await base.ReadAsync().ConfigureAwait(true);

        // Several can be under way, and an old answer must not take the place of a newer one.
        var turn = ++_asked;
        try
        {
            var printers = await Desk.Client.AskAsync(new ReadPrinters(), Desk.Session).ConfigureAwait(true);
            if (turn < _answered) return;
            (_answered, _printers, _isSilent) = (turn, printers, false);
        }
        catch (Exception problem) when (problem is SiteRefusedException { Code: not Desk.SignedOut } or NoConnectionException or OperationCanceledException)
        {
            if (turn >= _answered) _isSilent = problem is NoConnectionException;
        }

        Show();
    }

    protected override void Fill()
    {
        if (_printers is { } printers) _list.Fill([.. printers.Printers.Select(p => Describe(p, printers)), .. Unconnected.Select(Describe)]);
    }

    /// <summary>Nobody pressed a key who could be told what went wrong. The search can be started again at any time.</summary>
    private async Task FirstSearchAsync()
    {
        try
        {
            await SearchAsync().ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            // The page says that nothing was found.
        }
    }

    private async Task SearchAsync()
    {
        if (_isSearching) return;
        _isSearching = true;
        Show();
        try
        {
            _found = await Desk.Client.AskAsync(new FindPrinters(), Desk.Session).ConfigureAwait(true);
        }
        finally
        {
            (_isSearching, _hasSearched) = (false, true);
            Show();
        }
    }

    /// <summary>A printer was connected, changed or removed.</summary>
    private async Task ChangedAsync()
    {
        await ReadAsync().ConfigureAwait(true);
        Desk.Follow(FirstSearchAsync());
    }

    private Row Describe(PrinterStatus printer, PrinterList all) => new(printer.Name)
    {
        Group = Words["printers.connected"],
        Detail = $"{PrinterWords.Place(Words, printer.Address)} · {Words[$"paper.{printer.Paper}"]}",
        Middle = printer.Problem is { } problem ? $"{Words[$"printer.{problem}"]}: {Words[$"printer.{problem}.do"]}"
            : PrinterWords.Uses(Words, printer.Name, all, id => Work.Devices.FirstOrDefault(d => d.DeviceId == id)?.Name),
        Tone = printer.Problem is null ? RowTone.Ready : RowTone.Late,
        Choices = [Choice("printers.test", RowUse.Test), Choice("change", RowUse.Open)],
        Subject = printer.Name,
    };

    private Row Describe(FoundPrinter printer) => new(printer.Name ?? printer.Address)
    {
        Group = Words["printers.found"],
        Detail = Words[printer.Name is null ? "printers.in-network" : "printers.on-computer"],
        Choices = [Choice("printers.connect", RowUse.Open)],
        Subject = printer,
    };

    private RowChoice Choice(string word, RowUse use) => new(Words[word], string.Empty, true) { Subject = use };

    private Task TakeAsync(object? subject, object? use) => (subject, use) is (string name, RowUse.Test) ? _forms.TestAsync(name) : OpenAsync(subject);

    private Task OpenAsync(object? subject) => subject switch
    {
        string name => _forms.ChangeAsync(name),
        FoundPrinter found => _forms.ConnectAsync(found),
        _ => Task.CompletedTask,
    };

    /// <summary>What a button on a row does.</summary>
    private enum RowUse
    {
        /// <summary>The same as a press on the row.</summary>
        Open,

        /// <summary>Prints a test page.</summary>
        Test,
    }
}
