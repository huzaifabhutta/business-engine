using System.Net.Sockets;
using System.Threading.Channels;
using App.Desk.Closing;
using App.Desk.Connection;
using App.Desk.Control;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Start;
using App.Desk.Words;
using App.Screens;
using App.Site.Logs;
using App.Site.Printing;
using App.Site.Registration;
using Engine.Contracts.Health;
using Engine.Contracts.Security;
using Engine.Storage;

namespace App.Desk;

/// <summary>
/// The whole app without its window: which screen is open, who is signed in, and what every key and click does. Everything here runs on
/// the thread of the window.
/// </summary>
public sealed class Desk : Observable, IAsyncDisposable
{
    private const string LanguageName = "language";
    private const string TimePassed = "time.passed";
    internal const string SignedOut = "staff.signed-out";
    private const string NotRecognised = "device.not-recognised";
    private readonly DeskOptions _options;
    private readonly HttpClient _http;
    private readonly List<DeskScreen> _dialogs = [];
    private readonly HashSet<object> _running = [];
    private readonly HashSet<Task> _tasks = [];
    private readonly CancellationTokenSource _end = new();
    private bool _startsAgain;
    private CancellationTokenSource _session = new();
    private DeskScreen _screen;
    private DeskMessage? _message;
    private bool _isConnected = true;
    private IReadOnlyList<Fact> _warnings = [];
    private DeskWork? _work;
    private StaffInfo? _person;
    private SiteInfo? _site;

    /// <summary>Creates the app. Nothing happens before <see cref="Start"/>.</summary>
    /// <param name="options">What it needs.</param>
    public Desk(DeskOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;

        _http = new HttpClient(options.CreateNetwork()) { BaseAddress = options.Address, Timeout = Timeout.InfiniteTimeSpan };
        Client = new DeskClient(_http, options.Store, new SystemIdSource(options.Time), new SystemSecretSource(), options.Times);
        Words = new DeskWords(options.Businesses);
        Words.Language = options.Store.Read(LanguageName) ?? "en";
        _screen = new NoticeScreen(string.Empty);
        Sign = options.Control is { } control ? new ServerSign(Words, control) : null;
    }

    /// <summary>The open screen.</summary>
    public DeskScreen Screen => _screen;

    /// <summary>A small screen in front of it, or null.</summary>
    public DeskScreen? Dialog => _dialogs.LastOrDefault();

    /// <summary>What was just said, or null.</summary>
    public DeskMessage? Message => _message;

    /// <summary>Whether the site answers.</summary>
    public bool IsConnected
    {
        get => _isConnected;
        private set => Set(ref _isConnected, value);
    }

    /// <summary>What somebody has to take care of, such as a printer without paper. The value says what to do.</summary>
    public IReadOnlyList<Fact> Warnings => _warnings;

    /// <summary>What guests with a phone wait for, and how to get there from every screen. Null if nobody waits.</summary>
    public DeskAction? Guests { get; private set; }

    /// <summary>Whether this window is in the sandbox, with the switch, or null if there is nothing to say about it.</summary>
    public EnvironmentInfo? Environment { get; private set; }

    /// <summary>The name of the business and of the person who is signed in.</summary>
    public string Heading { get; private set; } = string.Empty;

    /// <summary>Where one can go from everywhere.</summary>
    public IReadOnlyList<DeskAction> Navigation { get; private set; } = [];

    /// <summary>Opens the list under the name of the person. Null while nobody is signed in.</summary>
    public DeskAction? More { get; private set; }

    /// <summary>How the server is, for the sign beside the clock. Null if this is not the main computer.</summary>
    public ServerSign? Sign { get; }

    /// <summary>Whether everything reads from right to left.</summary>
    public bool IsRightToLeft => Words.IsRightToLeft;

    internal DeskWords Words { get; }

    internal DeskClient Client { get; }

    internal TimeProvider Time => _options.Time;

    internal ClientTimes Times => _options.Times;

    internal IDeskStore Store => _options.Store;

    internal IReadOnlyList<ReportedFault> ReadFaults(DateTimeOffset since, CancellationToken cancel) => _options.ReadFaults(since, cancel);

    internal string? SaveFile(string name, string text) => _options.SaveFile(name, text);

    internal string? ChooseFile() => _options.ChooseFile();

    /// <summary>Whether the site runs on this computer, so that somebody here can look after its records.</summary>
    internal bool IsBesideSite => _options.Address.IsLoopback;

    /// <summary>Whether this is the main computer, which has a control panel.</summary>
    internal bool IsMainComputer => _options.Control is not null;

    /// <summary>The kinds of business that there are screens for.</summary>
    internal IReadOnlyList<DeskBusiness> Businesses => _options.Businesses;

    /// <summary>Whether the business has something to show on a display where nobody signs in.</summary>
    internal bool HasDisplays => _site is { } site && Businesses.Any(b => site.Modules.Contains(b.ModuleName) && b.HasDisplays(site));

    /// <summary>Asks where the business has work printed.</summary>
    internal async Task<IReadOnlyList<string>> ReadDestinationsAsync()
    {
        var names = new List<string>();
        foreach (var business in Businesses.Where(b => _site?.Modules.Contains(b.ModuleName) == true)) names.AddRange(await business.ReadDestinationsAsync(this).ConfigureAwait(true));
        return names;
    }

    /// <summary>The cash that was counted already. It stays when someone else signs in or changes the language.</summary>
    internal CashCounts Counts { get; } = new();

    /// <summary>Who is signed in, or null.</summary>
    internal StaffInfo? Person => _person;

    internal CancellationToken Session => _session.Token;

    /// <summary>What is still at work. Only tests need to know.</summary>
    internal bool IsBusy => _running.Count > 0;

    /// <summary>What to say while the site does not answer, or null.</summary>
    public string? Trouble => IsConnected ? null : Words["offline"];

    /// <summary>Prepares what is needed, and then looks for the site.</summary>
    public void Start()
    {
        Run(new DeskStep(_options, PrepareAsync));
        if (Sign is { } sign) Follow(WatchAsync(sign, _end.Token));
    }

    /// <summary>Shows how other devices connect. Somebody who answers a question at present is not disturbed.</summary>
    public void ShowCode() => Run(new DeskStep(nameof(ShowCode), async () =>
    {
        if (await OpenControlAsync().ConfigureAwait(true) is { } screen) await screen.Work.GoAsync(ControlPage.Phones).ConfigureAwait(true);
    }));

    /// <summary>Shows the question whether to restart the server.</summary>
    public void AskToRestart() => Run(new DeskStep(nameof(ShowCode), async () =>
    {
        if (Sign is { MayRestart: true } && await OpenControlAsync().ConfigureAwait(true) is { } screen) await screen.Work.Forms.AskToRestartAsync().ConfigureAwait(true);
    }));

    /// <summary>Someone wants to end the app. If others depend on it, they are asked once more.</summary>
    /// <param name="end">Ends it.</param>
    public void Leave(Action end)
    {
        ArgumentNullException.ThrowIfNull(end);
        if (!_options.HoldsSite())
        {
            end();
            return;
        }

        if (_dialogs.OfType<LeaveForm>().Any()) return;
        LeaveForm? form = null;
        form = new LeaveForm(Words, end, _options.Hide is not { } hide ? null : () =>
        {
            Close(form!);
            hide();
        });
        Open(form);
    }

    /// <summary>Takes a key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>Whether it means something. If not, it is ordinary typing.</returns>
    public bool Press(DeskKey key)
    {
        key = Mirror(key);
        var step = Dialog is { } dialog
            ? dialog.Press(key) ?? (key == DeskKey.Escape ? DeskStep.Now((dialog, key), () => Close(dialog)) : null)
            : _screen.Press(key) ?? FindNavigation(key);
        if (step is not null) Run(step);
        return step is not null;
    }

    /// <summary>
    /// In Urdu the next row stands on the left, so the arrows change sides. A drawing is never mirrored, because the real place is not either.
    /// </summary>
    private DeskKey Mirror(DeskKey key) => !IsRightToLeft || (Dialog ?? _screen).Active is ListPart { Shape: ListShape.Plan }
        ? key
        : key switch { DeskKey.Left => DeskKey.Right, DeskKey.Right => DeskKey.Left, _ => key };

    /// <summary>Someone clicked a button.</summary>
    /// <param name="action">The button.</param>
    public void Click(DeskAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Run((Dialog ?? _screen).Click(action));
    }

    /// <summary>Someone touched a row.</summary>
    /// <param name="list">The list.</param>
    /// <param name="row">The row.</param>
    public void Click(ListPart list, Row row)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(row);
        var wasActive = list.IsActive;
        Activate(list);
        Run(list.Click(row, wasActive));
    }

    /// <summary>Someone touched one of the choices of a row.</summary>
    /// <param name="list">The list.</param>
    /// <param name="row">The row.</param>
    /// <param name="choice">The choice.</param>
    public void Click(ListPart list, Row row, RowChoice choice)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(choice);
        Activate(list);
        Run(list.Click(row, choice));
    }

    /// <summary>Someone touched a part, so keys work on it now.</summary>
    /// <param name="part">The part.</param>
    public void Activate(Part part) => (Dialog ?? _screen).Activate(part);

    /// <summary>Someone typed while no field was active. If the screen has a field, the text goes there.</summary>
    /// <param name="text">The letters.</param>
    public void Type(string text)
    {
        var top = Dialog ?? _screen;
        var field = top.Active as TextPart ?? top.Parts.OfType<TextPart>().FirstOrDefault(p => p.TakesLetters);
        if (field is null) return;
        top.Activate(field);
        field.Type(text);
    }

    /// <summary>Someone takes back the last letter of the active field.</summary>
    public void Erase() => ((Dialog ?? _screen).Active as TextPart)?.Erase();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _session.CancelAsync().ConfigureAwait(true);
        await _end.CancelAsync().ConfigureAwait(true);
        _screen.Close();
        while (_tasks.Count > 0) await Task.WhenAll(_tasks).ConfigureAwait(true);
        _http.Dispose();
        _session.Dispose();
        _end.Dispose();
    }

    internal void Say(string text, bool isBad = false)
    {
        _message = new DeskMessage(text, isBad);
        Changed(nameof(Message));
    }

    /// <summary>Shows another screen.</summary>
    internal async Task GoAsync(DeskScreen screen)
    {
        _screen.Close();
        _dialogs.Clear();
        _screen = screen;
        Changed();
        await screen.OpenAsync().ConfigureAwait(true);
    }

    internal void Open(DeskScreen dialog)
    {
        _dialogs.Add(dialog);
        Changed(nameof(Dialog));
    }

    internal bool IsOpen(DeskScreen dialog) => _dialogs.Contains(dialog);

    internal void Close(DeskScreen dialog)
    {
        if (_dialogs.Remove(dialog)) Changed(nameof(Dialog));
    }

    /// <summary>Does something and says what went wrong, if anything did.</summary>
    internal void Run(DeskStep step)
    {
        if (_running.Add(step.Source)) Follow(RunAsync(step));
    }

    /// <summary>Tells the person why something did not work.</summary>
    internal void Explain(Exception problem)
    {
        switch (problem)
        {
            case SiteRefusedException { Code: SignedOut } when Client.Person is not null:
                Client.Forget();
                Begin();
                break;
            case SiteRefusedException refusal:
                Say(Words.Explain(refusal.Code, refusal.Message), isBad: true);
                break;
            case NoConnectionException:
                Say(Words["no-connection"], isBad: true);
                break;
            default:
                _options.Failed(problem);
                Say(Words["failed"], isBad: true);
                break;
        }
    }

    /// <summary>Someone signed in.</summary>
    internal async Task WorkAsync(SiteInfo site, StaffInfo person)
    {
        EndSession();

        // What somebody may do can have changed since they signed in.
        person = site.Staff.FirstOrDefault(s => s.UserId == person.UserId) ?? person;
        (_site, _person, Heading) = (site, person, $"{site.BusinessName} · {person.Name}");
        More = new DeskAction(person.Name, DeskKey.ControlM, OpenMoreAsync);
        ShowEnvironment();
        if (person.Role == StaffRole.Technician)
        {
            await LookAfterComputerAsync().ConfigureAwait(true);
            return;
        }

        var work = new DeskWork(this, site, person);

        // The new screen and its keys come together. Until then, the keys of the old one are the right ones.
        await work.RefreshAsync(null).ConfigureAwait(true);
        if (person.May(EnginePermissions.TakeOrders)) await work.Guests.ReadAsync().ConfigureAwait(true);
        _work = work;
        ShowGuests(work.Guests.Summary);
        Navigation =
        [
            .. work.Pages.Select(p => new DeskAction(p.Title, p.Key, () => GoAsync(p.Create()))
            {
                IsPage = true,
                IsUnderName = p.IsUnderName,
                IsOpen = () => p.Owns?.Invoke(_screen) == true,
                Counted = p.Counted,
            }),
            .. ControlAction(person.May(EnginePermissions.ManageDevices), null),
            new(Words["desk.more"], DeskKey.F9, () => { _options.OpenPage(new Uri(Client.Address, "/office")); return Task.CompletedTask; }) { IsUnderName = true },
            .. PersonActions(),
        ];
        await GoAsync(work.Pages is [var home, ..] ? home.Create() : new NoticeScreen(Words["desk.more"], new Fact(string.Empty, Words["desk.more-hint"]))).ConfigureAwait(true);
        Follow(ListenAsync(_session.Token));
        Follow(TakeCareAsync(_session.Token));
    }

    private DeskAction[] PersonActions() =>
    [
        new(Words["language"], DeskKey.F12, SwitchLanguageAsync) { IsUnderName = true },
        new(Words["sign-out"], DeskKey.F11, SignOutAsync) { IsUnderName = true },
    ];

    private Task OpenMoreAsync()
    {
        Open(new MoreScreen(this));
        return Task.CompletedTask;
    }

    /// <summary>A technician sees the control panel and nothing of the business. The site would refuse the rest as well.</summary>
    private async Task LookAfterComputerAsync()
    {
        _work = null;
        Navigation = [.. ControlAction(true, null), .. PersonActions()];
        await GoAsync(_options.Control is { } control
            ? ControlWork.Begin(this, control, mayChange: true, null)
            : new NoticeScreen(Words["desk.technician"], new Fact(string.Empty, Words["desk.technician-hint"]))).ConfigureAwait(true);
    }

    /// <summary>Asks again who waits, and says so above every screen.</summary>
    internal async Task ReadGuestsAsync()
    {
        if (_work is not { } work || !work.Person.May(EnginePermissions.TakeOrders)) return;
        await work.Guests.ReadAsync().ConfigureAwait(true);
        if (ReferenceEquals(work, _work)) ShowGuests(work.Guests.Summary);
    }

    internal async Task SwitchLanguageAsync()
    {
        Words.Language = Words.IsRightToLeft ? "en" : "ur";
        _options.Store.Write(LanguageName, Words.Language);
        if (_person is not { } person)
        {
            Begin();
            return;
        }

        var site = await Client.ReadSiteAsync(Words.Language, _session.Token).ConfigureAwait(true);
        await WorkAsync(Speak(site), person).ConfigureAwait(true);
    }

    private async Task PrepareAsync()
    {
        await GoAsync(new NoticeScreen(Words["desk.starting"])).ConfigureAwait(true);
        try
        {
            await _options.Prepare(_end.Token).ConfigureAwait(true);
        }
        catch (IOException problem)
        {
            _options.Failed(problem);
            var again = new DeskAction(Words["desk.start-again"], DeskKey.Enter, PrepareAsync) { IsMain = true };
            await GoAsync(new NoticeScreen(Words["desk.not-started"], new Fact(string.Empty, problem.Message, FactKind.Warning)) { Do = [again] }).ConfigureAwait(true);
            return;
        }

        Begin();
    }

    /// <summary>The site begins with other records, in which nobody is signed in yet.</summary>
    /// <param name="message">Why everyone has to sign in again.</param>
    internal void StartAgain(string message)
    {
        Client.Forget();
        Begin();
        Say(message);
    }

    /// <summary>The site starts again with the records of a backup, in which nobody is signed in yet.</summary>
    /// <param name="before">The ID of the start before it.</param>
    internal void StartAgain(Guid before)
    {
        Client.Forget();
        _ = BeginAndShowAsync(cancel => WaitForRecordsAsync(before, cancel));
    }

    private async Task WaitForRecordsAsync(Guid before, CancellationToken cancel)
    {
        await GoAsync(new NoticeScreen(Words["desk.restore.running"], new Fact(string.Empty, Words["desk.restore.keep-on"]))).ConfigureAwait(true);
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                if ((await Client.ReadBackupsAsync(cancel).ConfigureAwait(true)).Start != before)
                {
                    Say(Words["desk.restore.done"]);
                    return;
                }
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // It does not answer while it starts.
            }

            await Task.Delay(Times.Look, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private async Task SignOutAsync()
    {
        // The site also ends the connection for changes. Whoever listened to it would begin again too, and disturb the next person.
        EndSession();
        await Client.SignOutAsync(_end.Token).ConfigureAwait(true);
        Begin();
    }

    /// <summary>Changes from real sales to the sandbox, or back. Whoever is signed in is signed out.</summary>
    internal async Task ChangeEnvironmentAsync()
    {
        if (Client.Other is not { } other) return;
        EndSession();
        await Client.SignOutAsync(_end.Token).ConfigureAwait(true);
        Client.MoveTo(other);

        // Until the accounts of the other one are there, nobody can touch those of this one.
        await BeginAndShowAsync().ConfigureAwait(true);
    }

    /// <summary>Goes back to real sales, because the sandbox was turned off.</summary>
    internal void LeaveSandbox()
    {
        Client.MoveTo(_options.Address);
        Begin();
    }

    /// <summary>In the sandbox it is always said. The switch stands only where people sign in, so that nobody touches it by mistake.</summary>
    internal void ShowEnvironment()
    {
        var isSandbox = Client.Place?.IsTest ?? !Client.IsAtHome;
        var hasChoice = _person is null && Client.Other is not null;
        var now = isSandbox || hasChoice
            ? new EnvironmentInfo(isSandbox, isSandbox ? Words["environment.notice"] : null, Words["environment.live"], Words["environment.sandbox"], hasChoice) : null;
        if (now == Environment) return;
        Environment = now;
        Changed(nameof(Environment));
    }

    private SiteInfo Speak(SiteInfo site)
    {
        Words.Labels = site.Labels;
        return site;
    }

    /// <summary>From an unknown computer to a person who can sign in.</summary>
    internal void Begin() => _ = BeginAndShowAsync();

    /// <param name="first">What to wait for before it looks.</param>
    /// <returns>A task that ends when the first screen is there.</returns>
    private Task BeginAndShowAsync(Func<CancellationToken, Task>? first = null)
    {
        var shown = new TaskCompletionSource();
        EndSession();
        (_work, _site, _person, Heading) = (null, null, null, string.Empty);
        Navigation = [.. ControlAction(mayChange: false, BeginAsync)];
        More = null;
        _warnings = [];
        Guests = null;
        IsConnected = true;
        Follow(LookAsync(shown, first, _session.Token));
        Follow(WaitForUpdateAsync(_session.Token));
        return shown.Task;
    }

    /// <summary>Changes to a new version while nobody is signed in.</summary>
    private async Task WaitForUpdateAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested && !_startsAgain)
        {
            if (_options.IsOutdated())
            {
                _startsAgain = true;
                _options.StartAgain();
                return;
            }

            await Task.Delay(_options.Times.Look, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private Task BeginAsync()
    {
        Begin();
        return Task.CompletedTask;
    }

    /// <summary>The control panel, if this is the main computer.</summary>
    private IEnumerable<DeskAction> ControlAction(bool mayChange, Func<Task>? back)
    {
        if (_options.Control is not { } control) yield break;
        yield return new DeskAction(Words["desk.control"], DeskKey.F10, async () =>
        {
            // It is about the real system. Whoever practises is not signed in there.
            var isAway = !Client.IsAtHome;
            if (isAway) await ChangeEnvironmentAsync().ConfigureAwait(true);

            // While nobody is signed in, what looks for the site would put its own screen in front again.
            if (_work is null) EndSession();
            await GoAsync(ControlWork.Begin(this, control, mayChange && !isAway, isAway ? BeginAsync : back)).ConfigureAwait(true);
        })
        {
            // While nobody is signed in, there is no such list.
            IsUnderName = back is null,
        };
    }

    /// <summary>Goes to the control panel, unless a question is open.</summary>
    private async Task<ControlScreen?> OpenControlAsync()
    {
        if (Dialog is not null) return null;
        if (_screen is not ControlScreen && Navigation.FirstOrDefault(a => a.Key == DeskKey.F10) is { } page) await page.RunAsync().ConfigureAwait(true);
        return _screen as ControlScreen;
    }

    private async Task WatchAsync(ServerSign sign, CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            await sign.ReadAsync(Client, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            await Task.Delay(_options.Times.Care, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private void EndSession()
    {
        _session.Cancel();
        _session.Dispose();
        _session = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
    }

    private async Task LookAsync(TaskCompletionSource whenShown, Func<CancellationToken, Task>? first, CancellationToken cancel)
    {
        string? shown = null;
        try
        {
            if (first is not null) await first(cancel).ConfigureAwait(true);
            while (!cancel.IsCancellationRequested)
            {
                // The same screen stays, because someone may be reading or typing there.
                var (name, site, create) = await FindStartAsync(cancel).ConfigureAwait(true);
                if (cancel.IsCancellationRequested) return;

                // In the same moment as the screen. Whoever saw it change before would choose a name on a screen that is about to go.
                ShowEnvironment();
                if (site is not null && Client.Person is { } person)
                {
                    await WorkAgainAsync(site, person.Info).ConfigureAwait(true);
                    return;
                }

                if (name != shown) await GoAsync(create()).ConfigureAwait(true);
                shown = name;
                whenShown.TrySetResult();
                if (name is "people" or "name" or "set-up" or "replace") return;
                await Task.Delay(_options.Times.Look, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            }
        }
        finally
        {
            whenShown.TrySetResult();
        }
    }

    /// <summary>Goes on with a person who is signed in already. No one pressed a key who could be told to try again.</summary>
    private async Task WorkAgainAsync(SiteInfo site, StaffInfo person)
    {
        try
        {
            await WorkAsync(site, person).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // The app ends, or the person signed out already.
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            if (problem is SiteRefusedException { Code: SignedOut }) Client.Forget();
            await Task.Delay(_options.Times.Again, _session.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            if (!_end.IsCancellationRequested) Begin();
        }
    }

    private async Task<(string Name, SiteInfo? Site, Func<DeskScreen> Create)> FindStartAsync(CancellationToken cancel)
    {
        var language = new DeskAction(Words["language"], DeskKey.F12, SwitchLanguageAsync);
        try
        {
            var start = await Client.FindSiteAsync(cancel).ConfigureAwait(true);
            if (start is { IsClosing: true } && !Client.IsAtHome)
            {
                Client.MoveTo(_options.Address);
                start = await Client.FindSiteAsync(cancel).ConfigureAwait(true);
            }

            if (start is null)
            {
                if (_options.Address.IsLoopback && await Client.FindTakeoverAsync(cancel).ConfigureAwait(true) is { Step: not TakeoverStep.None } takeover)
                    return ("replace", null, () => new ReplaceScreen(this, takeover, Begin));
                return _options.Address.IsLoopback
                    ? ("set-up", null, () => new SetUpScreen(this, Begin)) : Notice("connect.no-site", new Fact(string.Empty, Words["desk.set-up.elsewhere"]));
            }

            var site = Speak(await Client.ReadSiteAsync(Words.Language, cancel).ConfigureAwait(true));
            return ("people", site, () => new PeopleScreen(this, site));
        }
        catch (SiteRefusedException refusal)
        {
            // The records of another computer are here now, and they know this app under another ID.
            if (refusal.Code == NotRecognised && _options.Address.IsLoopback && Client.IsAtHome && await FindOwnDeviceAsync(cancel).ConfigureAwait(true))
                return await FindStartAsync(cancel).ConfigureAwait(true);
            return refusal.Code switch
            {
                NotRecognised => ("name", null, () => new IntroduceScreen(this, Begin)),
                "device.not-approved" => Notice(
                    "connect.waiting", new Fact(string.Empty, Words["connect.waiting-explain"]), new Fact(string.Empty, DeviceForm.ShortCode(Client.Identity.DeviceId), FactKind.Large)),
                "device.blocked" => Notice("connect.blocked"),
                DamageInfo.Code => ("damage", null, () => DamageScreen.Create(this, refusal.Details, language, Begin)),
                _ => (refusal.Code, null, () => new NoticeScreen(Words.Explain(refusal.Code, refusal.Message)) { Do = [language] }),
            };
        }
        catch (NoConnectionException problem) when (problem.IsForTrust)
        {
            return Notice("desk.no-trust", new Fact(string.Empty, Words["desk.no-trust-hint"]));
        }
        catch (NoConnectionException) when (!Client.IsAtHome)
        {
            // The test database was closed, and nobody works in it at present.
            Client.MoveTo(_options.Address);
            return await FindStartAsync(cancel).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is NoConnectionException or OperationCanceledException)
        {
            return Notice("offline");
        }

        (string, SiteInfo?, Func<DeskScreen>) Notice(string key, params Fact[] facts) => (key, null, () => new NoticeScreen(Words[key], facts) { Do = [language] });
    }

    /// <summary>The site can stop just now, and then the next look finds out.</summary>
    private async Task<bool> FindOwnDeviceAsync(CancellationToken cancel)
    {
        try
        {
            return await Client.FindDeviceAsync(cancel).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            return false;
        }
    }

    private DeskStep? FindNavigation(DeskKey key) => (Guests?.Key == key ? Guests : key == DeskKey.ControlT && Environment is { HasChoice: true } now ? new DeskAction(now.Sandbox, key, ChangeEnvironmentAsync) : More?.Key == key ? More : Navigation.FirstOrDefault(a => a.Key == key)) is { } action ? _screen.Click(action) : null;

    private void ShowGuests(string? summary)
    {
        if (summary == Guests?.Label) return;
        Guests = summary is null ? null : new DeskAction(summary, DeskKey.ControlG, () => _work?.Guests.OpenAsync() ?? Task.CompletedTask) { IsMain = true };
        Changed(nameof(Guests));
    }

    /// <summary>Follows what happens at the site, and goes on after each interruption.</summary>
    private async Task ListenAsync(CancellationToken cancel)
    {
        var changes = Channel.CreateUnbounded<string?>();
        var work = UseChangesAsync(changes.Reader, cancel);
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                await Client.ListenAsync(type => changes.Writer.TryWrite(type), cancel).ConfigureAwait(true);
            }
            catch (SiteRefusedException refusal) when (refusal.Code is SignedOut or DamageInfo.Code or NotRecognised && !cancel.IsCancellationRequested)
            {
                // Damaged records do not sign anyone out. When they are repaired, the same person goes on. Restored ones may know this app under another ID.
                if (refusal.Code == SignedOut) Client.Forget();
                Begin();
                break;
            }
            catch (Exception problem) when (problem is SiteRefusedException or HttpRequestException or SocketException or IOException or OperationCanceledException)
            {
                // The connection ended. The line below says so.
            }

            if (cancel.IsCancellationRequested) break;
            if (!Client.IsAtHome)
            {
                // If only the connection was interrupted, the same person goes on there. Otherwise this window goes back to real sales.
                if (Client.Place?.IsClosing == true) LeaveSandbox();
                else Begin();
                break;
            }

            IsConnected = false;
            await Task.Delay(_options.Times.Again, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }

        changes.Writer.Complete();
        await work.ConfigureAwait(true);
    }

    private async Task UseChangesAsync(ChannelReader<string?> changes, CancellationToken cancel)
    {
        await foreach (var change in changes.ReadAllAsync(CancellationToken.None).ConfigureAwait(true))
        {
            if (cancel.IsCancellationRequested) continue;

            // Whatever was missed without a connection is read again. New settings can be about anything.
            var type = change == "settings.received" ? null : change;
            if (change is null) IsConnected = true;
            try
            {
                if ((type is null or "settings.applied") && _site is { } site && await HasOtherPartsAsync(site, cancel).ConfigureAwait(true))
                {
                    // Other pages are there now. The same person goes on, and what nobody saved yet is kept.
                    Begin();
                    continue;
                }

                if (_work is { } open) await open.RefreshAsync(type).ConfigureAwait(true);
                await _screen.UpdateAsync(type).ConfigureAwait(true);

                // The number beside a page can be another one now.
                Changed(nameof(Navigation));
                if (type is null || type.StartsWith("request.", StringComparison.Ordinal) || type.StartsWith("call.", StringComparison.Ordinal)) await ReadGuestsAsync().ConfigureAwait(true);
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // The next change, or the next connection, reads everything again.
            }
        }
    }

    /// <summary>Whether somebody switched a part of the program on or off since, or changed what this person may do.</summary>
    private async Task<bool> HasOtherPartsAsync(SiteInfo site, CancellationToken cancel)
    {
        var now = await Client.ReadSiteAsync(Words.Language, cancel).ConfigureAwait(true);
        return !now.Modules.SequenceEqual(site.Modules) || !now.Parts.SequenceEqual(site.Parts) || !PermissionsIn(now).SequenceEqual(PermissionsIn(site));

        IReadOnlyList<string> PermissionsIn(SiteInfo one) => one.Staff.FirstOrDefault(s => s.UserId == _person?.UserId)?.Permissions ?? [];
    }

    private async Task TakeCareAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                var health = await Client.AskAsync(new ReadHealth(), cancel).ConfigureAwait(true);
                var printers = await Client.AskAsync(new ReadPrinters(), cancel).ConfigureAwait(true);
                var until = health.LicensedUntil is { } end ? DeskWords.Day(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(end, Time.LocalTimeZone).DateTime)) : string.Empty;
                Fact[] warnings =
                [
                    .. health.Warnings.Select(w => new Fact(Words[w, ("date", until)], Words[$"{w}.do"], FactKind.Warning)),
                    .. printers.Printers.Where(p => p.Problem is not null)
                        .Select(p => new Fact($"{p.Name}: {Words[$"printer.{p.Problem}"]}", Words[$"printer.{p.Problem}.do"], FactKind.Warning)),
                ];
                if (!cancel.IsCancellationRequested && !warnings.SequenceEqual(_warnings))
                {
                    _warnings = warnings;
                    Changed(nameof(Warnings));
                }

                // For how long they wait goes on, also when nothing happens.
                if (!cancel.IsCancellationRequested) await ReadGuestsAsync().ConfigureAwait(true);
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // It looks again soon.
            }

            // The minutes go on, also when nothing happens.
            if (!cancel.IsCancellationRequested) await _screen.UpdateAsync(TimePassed).ConfigureAwait(true);
            await Task.Delay(_options.Times.Care, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private async Task RunAsync(DeskStep step)
    {
        try
        {
            await step.Run().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // The person signed out, or the app ends.
        }
        catch (Exception problem)
        {
            Explain(problem);
        }
        finally
        {
            _running.Remove(step.Source);
        }
    }

    /// <summary>Remembers work until it is done, so that nothing is cut off at the end and no fault stays unseen.</summary>
    internal void Follow(Task task)
    {
        _tasks.Add(task);
        _ = EndAsync();

        async Task EndAsync()
        {
            await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            _tasks.Remove(task);
            if (task.Exception is { } fault) _options.Failed(fault);
        }
    }
}
