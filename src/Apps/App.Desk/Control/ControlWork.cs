using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Health;
using App.Site.Licences;
using App.Site.Practice;
using App.Site.Sharing;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>
/// What the pages of the control panel share: how the system is, which devices there are, and the way from one page to another. It also works
/// while nobody is signed in or the system is off. Then it knows only what everyone may know.
/// </summary>
internal sealed class ControlWork
{
    private readonly ISiteControl _control;
    private ControlScreen? _open;
    private bool _isChanging;
    private int _asked;
    private int _answered;

    private ControlWork(Desk desk, ISiteControl control, bool mayChange, Func<Task>? leave)
    {
        (Desk, _control, MayChange, Leave) = (desk, control, mayChange, leave);
        Forms = new ServerForms(desk, control, ChangeAsync);
    }

    /// <summary>The app.</summary>
    public Desk Desk { get; }

    /// <summary>Whether the person who is signed in may change devices and sharing.</summary>
    public bool MayChange { get; }

    /// <summary>Where Escape leads from the first page, or null if the person is signed in and goes on with another page.</summary>
    public Func<Task>? Leave { get; }

    /// <summary>Asks before something happens that everyone in the building notices.</summary>
    public ServerForms Forms { get; }

    /// <summary>How the system is, or null before that is known.</summary>
    public SiteState? State { get; private set; }

    /// <summary>How its parts are. Empty before that is known.</summary>
    public IReadOnlyList<PartState> Status { get; private set; } = [];

    /// <summary>How other devices connect, or null if that is not known.</summary>
    public SharingInfo? Sharing { get; private set; }

    /// <summary>The devices, for whoever may change them.</summary>
    public IReadOnlyList<DeviceInfo> Devices { get; private set; } = [];

    /// <summary>The sandbox, for whoever may change devices, while the system runs.</summary>
    public TestDatabaseInfo? Sandbox { get; private set; }

    /// <summary>How many devices wait for approval.</summary>
    public int Waiting => Devices.Count(d => d.State == DeviceState.Waiting);

    /// <summary>What needs somebody, the worst first.</summary>
    public IReadOnlyList<PartState> Needs => [.. Status.Where(p => p.Level is PartLevel.Problem or PartLevel.Warning).OrderBy(p => p.Level == PartLevel.Problem ? 0 : 1)];

    /// <summary>Whether printers and the tax connection can be opened. Also before the state is known, because whoever knows the key presses it at once.</summary>
    public bool MayOpenAll => MayChange && State is (null or SiteState.Running or SiteState.RunningElsewhere);

    /// <summary>Whether a backup can be made now.</summary>
    public bool MayBackUp => MayChange && Find(SitePart.Backup) is { Code: not ("unknown" or "not-set-up") };

    /// <summary>Whether the licence can be renewed now.</summary>
    public bool MayRenew => MayChange && Find(SitePart.Licence) is { Code: not ("unknown" or "not-set-up" or "not-used") };

    /// <summary>The pages that this person can open at present.</summary>
    public IEnumerable<ControlPage> Pages => Enum.GetValues<ControlPage>().Where(p => p is not (ControlPage.Printers or ControlPage.Tax) || MayOpenAll);

    /// <summary>Opens the control panel.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="control">Starts and stops the system.</param>
    /// <param name="mayChange">Whether the person who is signed in may change devices and sharing.</param>
    /// <param name="leave">Where Escape leads, or null if the person is signed in and goes on with another page.</param>
    /// <returns>Its first page.</returns>
    public static ControlScreen Begin(Desk desk, ISiteControl control, bool mayChange, Func<Task>? leave)
    {
        var work = new ControlWork(desk, control, mayChange, leave);
        return work._open = new OverviewScreen(work);
    }

    /// <summary>What a page is called.</summary>
    public string NameOf(ControlPage page) => page switch
    {
        ControlPage.Phones => Desk.Words["desk.control.phones"],
        ControlPage.Printers => Desk.Words["printers"],
        ControlPage.Tax => Find(SitePart.Tax)?.Name is { } name ? Desk.Words["desk.control.tax", ("name", name)] : Desk.Words["tax.short"],
        ControlPage.Backup => Desk.Words["part.Backup"],
        ControlPage.Help => Desk.Words["desk.control.help"],
        _ => Desk.Words["desk.control.overview"],
    };

    /// <summary>How one part is, or null before that is known.</summary>
    public PartState? Find(SitePart part) => Status.FirstOrDefault(p => p.Part == part);

    /// <summary>One part in words, or null before it is known.</summary>
    public Row? Describe(SitePart part) => Find(part) is { } found ? PartRows.Describe(Desk.Words, [found], Desk.Time.LocalTimeZone).Single() : null;

    /// <summary>Opens a page.</summary>
    public Task GoAsync(ControlPage page) => GoAsync(page switch
    {
        ControlPage.Phones => new PhonesScreen(this),
        ControlPage.Printers => new PrintersScreen(this),
        ControlPage.Tax when Desk.Person is { } person => new TaxConnectionScreen(this, person),
        ControlPage.Backup => new BackupScreen(this),
        ControlPage.Help => new HelpScreen(this),
        _ => new OverviewScreen(this),
    });

    /// <summary>Opens the report for support.</summary>
    public Task GoToReportAsync() => GoAsync(new SupportScreen(this, _control));

    /// <summary>Lets other devices connect, or ends that.</summary>
    public async Task ShareAsync(bool isOn)
    {
        await Desk.Client.SendAsync(new ShareOverNetwork(isOn), Desk.Session).ConfigureAwait(true);
        await ReadAsync().ConfigureAwait(true);
    }

    /// <summary>Asks for a new licence now.</summary>
    public async Task RenewLicenceAsync()
    {
        await Desk.Client.SendAsync(new RenewLicence(), Desk.Session).ConfigureAwait(true);
        Desk.Say(Desk.Words["desk.control.renew-started"]);
    }

    /// <summary>Starts the system.</summary>
    public Task StartAsync() => ChangeAsync(() => _control.StartAsync(Desk.Session));

    /// <summary>Reads how everything is, and shows it.</summary>
    public async Task ReadAsync()
    {
        // Several can be under way. An old answer must not take the place of a newer one, but until that one is here, it is the best there is.
        var turn = ++_asked;
        try
        {
            var state = await _control.ReadAsync(Desk.Session).ConfigureAwait(true);

            // Halfway through a start or a stop, it would look like the opposite.
            if (_isChanging || turn < _answered) return;
            State = state;
            if (state is not (SiteState.Running or SiteState.RunningElsewhere))
            {
                Forget(state == SiteState.Stopped ? PartRows.Stopped : []);
                return;
            }

            var parts = await Desk.Client.ReadPartsAsync(Desk.Session).ConfigureAwait(true);
            if (turn < _answered) return;
            Status = parts;
            if (MayChange) await ReadAllAsync(turn).ConfigureAwait(true);
            else if (await Desk.Client.FindSharingAsync(Desk.Session).ConfigureAwait(true) is var sharing && turn >= _answered) Sharing = sharing;
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            // For example someone who was removed from the staff meanwhile.
            if (problem is SiteRefusedException { Code: Desk.SignedOut })
            {
                Desk.Explain(problem);
                return;
            }

            if (turn >= _answered && !_isChanging) Forget(problem is NoConnectionException ? PartRows.Silent : []);
        }
        finally
        {
            if (turn >= _answered)
            {
                _answered = turn;
                _open?.Show();
            }
        }
    }

    private async Task ReadAllAsync(int turn)
    {
        var sharing = await Desk.Client.AskAsync(new ReadSharing(), Desk.Session).ConfigureAwait(true);
        var devices = await Desk.Client.AskAsync(new ListDevices(), Desk.Session).ConfigureAwait(true);
        var sandbox = await Desk.Client.AskAsync(new ReadTestDatabase(), Desk.Session).ConfigureAwait(true);
        if (turn >= _answered) (Sharing, Devices, Sandbox) = (sharing, devices, sandbox);
    }

    private void Forget(IReadOnlyList<PartState> status) => (Status, Sharing, Devices, Sandbox) = (status, null, [], null);

    private Task GoAsync(ControlScreen page)
    {
        _open = page;
        return Desk.GoAsync(page);
    }

    private async Task ChangeAsync(Func<Task> change)
    {
        _answered = ++_asked;
        (_isChanging, State) = (true, SiteState.Changing);
        Forget([]);
        _open?.Show();
        try
        {
            await change().ConfigureAwait(true);
        }
        catch (IOException problem)
        {
            Desk.Say(problem.Message, isBad: true);
        }
        finally
        {
            _isChanging = false;
        }

        await ReadAsync().ConfigureAwait(true);
    }
}
