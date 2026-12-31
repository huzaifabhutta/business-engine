using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Printing;
using App.Printing.Layout;
using App.Site.Health;
using App.Site.Licences;
using App.Site.Printing;
using App.Site.Sharing;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>
/// The control panel of the main computer: whether the system runs, how other devices connect, and which devices and printers there are.
/// It also opens while nobody is signed in or the system is off. Then it shows only what everyone may know.
/// </summary>
internal sealed class ControlScreen : DeskScreen, IPictureScreen
{
    /// <summary>Large enough for the camera of a cheap phone, one step away.</summary>
    private const int CodeWidth = 360;

    private readonly Desk _desk;
    private readonly ISiteControl _control;
    private readonly ServerForms _forms;
    private readonly bool _mayChange;
    private readonly ListPart _parts;
    private readonly ListPart _devices;
    private readonly ListPart _printers;
    private readonly SandboxPart _sandbox;
    private IReadOnlyList<DeviceInfo> _known = [];
    private bool _isOpen = true;
    private bool _isChanging;
    private SiteState? _state;
    private SharingInfo? _sharing;
    private IReadOnlyList<PartState> _status = [];
    private bool _isRead;
    private string? _drawn;
    private int _asked;
    private int _answered;

    /// <summary>Creates the screen.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="control">Starts and stops the system.</param>
    /// <param name="mayChange">Whether the person who is signed in may change devices and sharing.</param>
    /// <param name="back">Where Escape leads, or null if the person is signed in and goes on with another page.</param>
    public ControlScreen(Desk desk, ISiteControl control, bool mayChange, Func<Task>? back)
    {
        (_desk, _control, _mayChange, Back) = (desk, control, mayChange, back);
        _forms = new ServerForms(desk, control, ChangeAsync);
        _sandbox = new SandboxPart(desk, mayChange ? ConnectTaxAsync : null, ReadAsync);
        _parts = new ListPart(desk.Words["part.status"], row => OpenPartAsync(row.Subject)) { Shape = ListShape.Wide };
        _devices = new ListPart(desk.Words["devices"], row =>
        {
            new DeviceForm(desk).Open(_known.Single(d => d.DeviceId.Equals(row.Subject)));
            return Task.CompletedTask;
        });
        _printers = new ListPart(desk.Words["printers"], row => _forms.AskToPrintAsync((string)row.Subject!)) { WhenEmpty = desk.Words["desk.control.no-printers"] };
    }

    public override string Title => _desk.Words["desk.control"];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (_state is not { } state) return [new(string.Empty, _desk.Words["desk.starting"])];
            var facts = new List<Fact> { state == SiteState.Changing || _status.Count == 0 ? new(string.Empty, _desk.Words["desk.state.Changing"], FactKind.Large) : PartRows.Sum(_desk.Words, _status) };
            if (state == SiteState.RunningElsewhere) facts.Add(new Fact(string.Empty, _desk.Words["desk.state.RunningElsewhere"], FactKind.Hint));
            if (_sharing is { } sharing) AddSharing(facts, sharing);
            return facts;
        }
    }

    public override IReadOnlyList<Part> Parts => _status.Count == 0 ? [] : _isRead ? [_parts, _sandbox.Part, _devices, _printers] : [_parts];

    /// <summary>The address as a code, so that nobody has to type it into a tablet.</summary>
    public IReadOnlyList<DotImage> Picture { get; private set; } = [];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _sharing is { CanChange: true } sharing
            ? [new(_desk.Words[sharing.IsOn ? "sharing.stop" : "sharing.start"], DeskKey.F5, () => ShareAsync(!sharing.IsOn)) { IsMain = !sharing.IsOn }] : Array.Empty<DeskAction>(),
        .. _state switch
        {
            SiteState.Stopped => [new(_desk.Words["desk.control.start"], DeskKey.F6, StartAsync) { IsMain = true }],
            SiteState.Running =>
            [
                new(_desk.Words["desk.control.restart"], DeskKey.F8, _forms.AskToRestartAsync),
                new(_desk.Words["desk.control.stop"], DeskKey.F6, _forms.AskToStopAsync) { IsDanger = true },
            ],
            _ => Array.Empty<DeskAction>(),
        },
        .. MayConnectTax ? [new(_desk.Words["part.Tax"], DeskKey.F7, ConnectTaxAsync)] : Array.Empty<DeskAction>(),
        .. _status.Count == 0 ? Array.Empty<DeskAction>() : [new(_desk.Words["support-file"], DeskKey.ControlH, ShowSupportAsync)],
        .. Back is null ? Array.Empty<DeskAction>() : [new(_desk.Words["sign-in.back"], DeskKey.Escape, Back)],
    ];

    internal override Func<Task>? Back { get; }

    /// <summary>Asks whether to restart the server.</summary>
    internal Task AskToRestartAsync() => _forms.AskToRestartAsync();

    /// <summary>Also before the state is known, because whoever knows the key presses it at once.</summary>
    private bool MayConnectTax => _mayChange && _state is (null or SiteState.Running or SiteState.RunningElsewhere);

    internal override Task OpenAsync()
    {
        _desk.Follow(LookAsync());
        return Task.CompletedTask;
    }

    internal override Task UpdateAsync(string? type) => type is null || type.StartsWith("device.", StringComparison.Ordinal) ? ReadAsync() : Task.CompletedTask;

    internal override void Close() => _isOpen = false;

    private void AddSharing(List<Fact> facts, SharingInfo sharing)
    {
        if (sharing.Address is { } address) facts.Add(new Fact(_desk.Words["devices.connect"], address, FactKind.Large));
        else facts.Add(new Fact(string.Empty, _desk.Words[sharing.IsOn ? "sharing.no-network" : "devices.only-here"], sharing.IsOn ? FactKind.Warning : FactKind.Plain));
        if (sharing.Fingerprint is { } fingerprint) facts.Add(new Fact(_desk.Words["devices.compare"], fingerprint));
        if (sharing.Address is not null && _mayChange) facts.Add(new Fact(string.Empty, _desk.Words["desk.control.private"], FactKind.Hint));
        if (sharing is { IsOn: false, CanChange: true }) facts.Add(new Fact(string.Empty, _desk.Words["sharing.explain"], FactKind.Hint));
    }

    /// <summary>Looks again and again, because the system can also stop by itself.</summary>
    private async Task LookAsync()
    {
        while (_isOpen)
        {
            await ReadAsync().ConfigureAwait(true);
            await Task.Delay(_desk.Times.Look, _desk.Session).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private async Task ReadAsync()
    {
        // Several can be under way. An old answer must not take the place of a newer one, but until that one is here, it is the best there is.
        var turn = ++_asked;
        try
        {
            var state = await _control.ReadAsync(_desk.Session).ConfigureAwait(true);

            // Halfway through a start or a stop, it would look like the opposite.
            if (_isChanging || turn < _answered) return;
            _state = state;
            if (state is not (SiteState.Running or SiteState.RunningElsewhere))
            {
                (_sharing, _isRead) = (null, false);
                Show(state == SiteState.Stopped ? PartRows.Stopped : []);
                return;
            }

            var parts = await _desk.Client.ReadPartsAsync(_desk.Session).ConfigureAwait(true);
            if (turn < _answered) return;
            Show(parts);
            if (_mayChange) await ReadAllAsync(turn).ConfigureAwait(true);
            else if (await _desk.Client.FindSharingAsync(_desk.Session).ConfigureAwait(true) is var sharing && turn >= _answered) _sharing = sharing;
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            // For example someone who was removed from the staff meanwhile.
            if (problem is SiteRefusedException { Code: Desk.SignedOut })
            {
                _desk.Explain(problem);
                return;
            }

            if (turn >= _answered && !_isChanging)
            {
                (_sharing, _isRead) = (null, false);
                Show(problem is NoConnectionException ? PartRows.Silent : []);
            }
        }
        finally
        {
            if (turn >= _answered)
            {
                _answered = turn;
                Draw();
            }
        }
    }

    private void Show(IReadOnlyList<PartState> parts)
    {
        _status = parts;
        _parts.Fill(PartRows.Describe(_desk.Words, parts, _desk.Time.LocalTimeZone)
            .Select(row => row.Subject is SitePart.Backup && MayBackUp ? row with { Value = _desk.Words["desk.control.back-up"] }
                : row.Subject is SitePart.Licence && MayRenew ? row with { Value = _desk.Words["desk.control.renew"] } : row));
    }

    private async Task ReadAllAsync(int turn)
    {
        var sharing = await _desk.Client.AskAsync(new ReadSharing(), _desk.Session).ConfigureAwait(true);
        var devices = await _desk.Client.AskAsync(new ListDevices(), _desk.Session).ConfigureAwait(true);
        var printers = await _desk.Client.AskAsync(new ReadPrinters(), _desk.Session).ConfigureAwait(true);
        var sandbox = await _sandbox.ReadAsync().ConfigureAwait(true);
        if (turn < _answered) return;
        (_sharing, _isRead, _known) = (sharing, true, devices);
        _sandbox.Show(sandbox);
        _devices.Fill(devices.OrderBy(d => d.State).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(Describe));
        _printers.Fill(printers.Printers.Select(p => new Row(p.Name)
        {
            Detail = p.Address,
            Badge = p.Problem is { } problem ? _desk.Words[$"printer.{problem}"] : null,
            Subject = p.Name,
        }));
    }

    private Row Describe(DeviceInfo device) => new($"{device.Name} · {DeviceForm.ShortCode(device.DeviceId)}")
    {
        Detail = string.Join(" · ", new[]
        {
            device.DeviceId == _desk.Client.Identity.DeviceId ? _desk.Words["devices.this"] : _desk.Words[$"devices.{device.State}"],
            device.Use == DeviceUse.Display ? _desk.Words["devices.use-Display"] : null,
            device.StationCode is { } station ? $"{_desk.Words["devices.station"]}: {station}" : null,
        }.OfType<string>()),
        Badge = device.State == DeviceState.Waiting ? _desk.Words["devices.approve"] : null,
        Subject = device.DeviceId,
    };

    private void Draw()
    {
        // The same picture stays, so that it does not flicker under the camera.
        if (_sharing?.Address != _drawn)
        {
            _drawn = _sharing?.Address;
            Picture = _drawn is { } address && QrPicture.Draw(address, CodeWidth, CodeWidth) is { } code ? [code] : [];
        }

        Refresh();
    }

    private async Task ShareAsync(bool isOn)
    {
        await _desk.Client.SendAsync(new ShareOverNetwork(isOn), _desk.Session).ConfigureAwait(true);
        await ReadAsync().ConfigureAwait(true);
    }

    private bool MayBackUp => _mayChange && _status.Any(p => p.Part == SitePart.Backup && p.Code is not ("unknown" or "not-set-up"));

    private bool MayRenew => _mayChange && _status.Any(p => p.Part == SitePart.Licence && p.Code is not ("unknown" or "not-set-up" or "not-used"));

    private Task OpenPartAsync(object? part) => part switch
    {
        SitePart.Tax when MayConnectTax => ConnectTaxAsync(),
        SitePart.Backup when MayBackUp => _forms.AskToBackUpAsync(),
        SitePart.Licence when MayRenew => RenewLicenceAsync(),
        _ => Task.CompletedTask,
    };

    private async Task RenewLicenceAsync()
    {
        await _desk.Client.SendAsync(new RenewLicence(), _desk.Session).ConfigureAwait(true);
        _desk.Say(_desk.Words["desk.control.renew-started"]);
    }

    private Task ConnectTaxAsync() => _desk.Person is { } person ? _desk.GoAsync(new TaxConnectionScreen(_desk, person, ReturnAsync)) : Task.CompletedTask;

    private Task ShowSupportAsync() => _desk.GoAsync(new SupportScreen(_desk, _control, _status, _mayChange, ReturnAsync));

    private Task ReturnAsync() => _desk.GoAsync(new ControlScreen(_desk, _control, _mayChange, Back));

    private Task StartAsync() => ChangeAsync(() => _control.StartAsync(_desk.Session));

    private async Task ChangeAsync(Func<Task> change)
    {
        _answered = ++_asked;
        (_isChanging, _state, _sharing, _isRead) = (true, SiteState.Changing, null, false);
        Show([]);
        Draw();
        try
        {
            await change().ConfigureAwait(true);
        }
        catch (IOException problem)
        {
            _desk.Say(problem.Message, isBad: true);
        }
        finally
        {
            _isChanging = false;
        }

        await ReadAsync().ConfigureAwait(true);
    }
}
