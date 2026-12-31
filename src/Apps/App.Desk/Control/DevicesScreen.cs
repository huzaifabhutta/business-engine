using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Printing;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>
/// The tab of the control panel with everything that is connected to this computer: printers, printers that could be connected, and
/// tablets, phones and counters.
/// </summary>
internal sealed class DevicesScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly Func<Task> _back;
    private readonly ControlTabs _tabs;
    private readonly ListPart _list;
    private readonly PrinterForms _forms;
    private IReadOnlyList<FoundPrinter> _found = [];
    private PrinterList? _printers;
    private IReadOnlyList<DeviceInfo> _devices = [];
    private bool _isOpen = true;
    private bool _isSearching;
    private bool _isSilent;
    private int _asked;
    private int _answered;

    /// <summary>Creates the screen.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="go">Opens another tab.</param>
    public DevicesScreen(Desk desk, Func<ControlTab, Task> go)
    {
        (_desk, _back) = (desk, () => go(ControlTab.Status));
        _tabs = new ControlTabs(desk, ControlTab.Devices, go);
        _forms = new PrinterForms(desk, ChangedAsync);
        _list = new ListPart(desk.Words["devices"], row => OpenAsync(row.Subject)) { Shape = ListShape.Wide, Take = (row, choice) => TakeAsync(row.Subject, choice.Subject) };
        _tabs.Show(Enum.GetValues<ControlTab>());
    }

    public override string Title => _desk.Words["devices"];

    public override IReadOnlyList<Fact> Facts =>
    [
        .. _isSilent ? [new(string.Empty, _desk.Words["offline"], FactKind.Warning)] : Array.Empty<Fact>(),
        new(string.Empty, _isSearching ? _desk.Words["printers.searching"] : Unconnected.Count() is > 0 and var count ? _desk.Words["printers.found-count", ("count", count)] : _desk.Words["printers.found-none"], FactKind.Large),
        new(string.Empty, _desk.Words["printers.usb-hint"], FactKind.Hint),
        new(string.Empty, _desk.Words["devices.how"], FactKind.Hint),
    ];

    public override IReadOnlyList<Part> Parts => _printers is null ? [_tabs.Part] : [_list, _tabs.Part];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(_desk.Words["printers.type-address"], DeskKey.F6, () => _forms.ConnectAsync(null), () => _printers is not null),
        new(_desk.Words["printers.search"], DeskKey.F5, SearchAsync, () => !_isSearching) { IsMain = true },
        .. _tabs.Actions,
        new(_desk.Words["back"], DeskKey.Escape, _back),
    ];

    internal override Func<Task>? Back => _back;

    /// <summary>A printer that was connected since the search is no news any more.</summary>
    private IEnumerable<FoundPrinter> Unconnected => _found.Where(f => _printers?.Printers.Any(p => p.Address == f.Address) != true);

    internal override Task OpenAsync()
    {
        _desk.Follow(LookAsync());
        _desk.Follow(FirstSearchAsync());
        return Task.CompletedTask;
    }

    internal override Task UpdateAsync(string? type) => type is null || type.StartsWith("device.", StringComparison.Ordinal) ? ReadAsync() : Task.CompletedTask;

    internal override void Close() => _isOpen = false;

    private async Task LookAsync()
    {
        // When the app ends, nothing takes time any more. Without this look at the session, the window would never get its turn to close.
        var session = _desk.Session;
        while (_isOpen && !session.IsCancellationRequested)
        {
            await ReadAsync().ConfigureAwait(true);
            await Task.Delay(_desk.Times.Look, session).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private async Task ReadAsync()
    {
        // Several can be under way, and an old answer must not take the place of a newer one.
        var turn = ++_asked;
        try
        {
            var printers = await _desk.Client.AskAsync(new ReadPrinters(), _desk.Session).ConfigureAwait(true);
            var devices = await _desk.Client.AskAsync(new ListDevices(), _desk.Session).ConfigureAwait(true);
            if (turn < _answered) return;
            (_answered, _printers, _devices, _isSilent) = (turn, printers, devices, false);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            // For example someone who was removed from the staff meanwhile.
            if (problem is SiteRefusedException { Code: Desk.SignedOut })
            {
                _desk.Explain(problem);
                return;
            }

            if (turn >= _answered) _isSilent = problem is NoConnectionException;
        }

        Draw();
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
        Draw();
        try
        {
            _found = await _desk.Client.AskAsync(new FindPrinters(), _desk.Session).ConfigureAwait(true);
        }
        finally
        {
            _isSearching = false;
            Draw();
        }
    }

    /// <summary>A printer was connected, changed or removed.</summary>
    private async Task ChangedAsync()
    {
        await ReadAsync().ConfigureAwait(true);
        _desk.Follow(FirstSearchAsync());
    }

    private void Draw()
    {
        _tabs.Show(Enum.GetValues<ControlTab>(), _devices.Count(d => d.State == DeviceState.Waiting));
        if (_printers is { } printers)
        {
            _list.Fill(
            [
                .. printers.Printers.Select(p => Describe(p, printers)),
                .. Unconnected.Select(Describe),
                .. _devices.OrderBy(d => d.State).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(Describe),
            ]);
            _tabs.Yield(this, _list);
        }

        Refresh();
    }

    private Row Describe(PrinterStatus printer, PrinterList all) => new(printer.Name)
    {
        Group = _desk.Words["printers"],
        Detail = $"{PrinterWords.Place(_desk.Words, printer.Address)} · {_desk.Words[$"paper.{printer.Paper}"]}",
        Middle = printer.Problem is { } problem ? $"{_desk.Words[$"printer.{problem}"]}: {_desk.Words[$"printer.{problem}.do"]}"
            : PrinterWords.Uses(_desk.Words, printer.Name, all, id => _devices.FirstOrDefault(d => d.DeviceId == id)?.Name),
        Tone = printer.Problem is null ? RowTone.Ready : RowTone.Late,
        Choices = [Choice("printers.test", RowUse.Test), Choice("change", RowUse.Open)],
        Subject = printer.Name,
    };

    private Row Describe(FoundPrinter printer) => new(printer.Name ?? printer.Address)
    {
        Group = _desk.Words["printers.found"],
        Detail = _desk.Words[printer.Name is null ? "printers.in-network" : "printers.on-computer"],
        Choices = [Choice("printers.connect", RowUse.Open)],
        Subject = printer,
    };

    private Row Describe(DeviceInfo device)
    {
        var isThis = device.DeviceId == _desk.Client.Identity.DeviceId;
        return new($"{device.Name} · {DeviceForm.ShortCode(device.DeviceId)}")
        {
            Group = _desk.Words["devices.others"],
            Detail = string.Join(" · ", new[]
            {
                device.Use == DeviceUse.Display ? _desk.Words["devices.use-Display"] : null,
                device.StationCode is { } station ? $"{_desk.Words["devices.station"]}: {station}" : null,
            }.OfType<string>()) is { Length: > 0 } detail ? detail : null,
            Middle = isThis ? _desk.Words["devices.this"] : _desk.Words[$"devices.{device.State}"],
            Tone = device.State switch { DeviceState.Waiting => RowTone.Due, DeviceState.Approved => RowTone.Ready, _ => RowTone.None },
            IsFaint = device.State == DeviceState.Blocked,
            Choices = device.State switch
            {
                DeviceState.Waiting => [Choice("devices.approve", RowUse.Open)],
                DeviceState.Approved when !isThis => [Choice("devices.block", RowUse.Open)],
                _ => [],
            },
            Subject = device.DeviceId,
        };
    }

    private RowChoice Choice(string word, RowUse use) => new(_desk.Words[word], string.Empty, true) { Subject = use };

    private Task TakeAsync(object? subject, object? use) => (subject, use) is (string name, RowUse.Test) ? _forms.TestAsync(name) : OpenAsync(subject);

    private Task OpenAsync(object? subject)
    {
        switch (subject)
        {
            case string name: return _forms.ChangeAsync(name);
            case FoundPrinter found: return _forms.ConnectAsync(found);
            case Guid id when _devices.FirstOrDefault(d => d.DeviceId == id) is { } device:
                new DeviceForm(_desk).Open(device);
                break;
        }

        return Task.CompletedTask;
    }

    /// <summary>What a button on a row does.</summary>
    private enum RowUse
    {
        /// <summary>The same as a press on the row.</summary>
        Open,

        /// <summary>Prints a test page.</summary>
        Test,
    }
}
