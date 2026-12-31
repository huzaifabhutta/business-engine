using App.Desk.Parts;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;

namespace App.Desk.Control;

/// <summary>
/// Connects the branch to the tax authority. Whoever looks after the computer enters the numbers and codes and checks the program of the
/// authority. An owner goes live.
/// </summary>
internal sealed class TaxConnectionScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly StaffInfo _person;
    private readonly Func<Task> _back;
    private readonly ControlTabs _tabs;
    private readonly ListPart _steps;
    private readonly Dictionary<TaxStep, bool> _isDone = [];
    private TaxConnection? _known;
    private bool? _answers;

    /// <summary>Creates the screen.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="person">Who is signed in.</param>
    /// <param name="go">Opens another tab.</param>
    public TaxConnectionScreen(Desk desk, StaffInfo person, Func<ControlTab, Task> go)
    {
        (_desk, _person, _back, _tabs) = (desk, person, () => go(ControlTab.Status), new ControlTabs(desk, ControlTab.Tax, go));
        _tabs.Show(Enum.GetValues<ControlTab>());
        _steps = new ListPart(desk.Words["tax-link.steps"], row => EnterAsync((TaxStep)row.Subject!)) { Shape = ListShape.Wide };
    }

    public override string Title => _desk.Words["tax-link", ("name", Name)];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (_known is not { } known) return [new(string.Empty, _desk.Words["desk.state.Changing"])];
            if (!known.IsSupported)
            {
                return
                [
                    new(string.Empty, _desk.Words["part.Tax.no-program", ("name", Name)], FactKind.Warning),
                    .. known.IsTest && !known.AreRatesConfirmed ? [new(string.Empty, _desk.Words["tax-link.Rates.do"])] : Array.Empty<Fact>(),
                    .. known is { IsTest: false, IsConnected: false } ? [new(string.Empty, _desk.Words["tax-link.alone-hint", ("name", Name)])] : Array.Empty<Fact>(),
                ];
            }

            var state = !known.IsTest ? known.IsConnected ? "live" : "alone" : IsReady ? "ready" : "test";
            var facts = new List<Fact>
            {
                new(string.Empty, _desk.Words[$"tax-link.{state}", ("name", Name)], FactKind.Large), new(string.Empty, _desk.Words[$"tax-link.{state}-hint", ("name", Name)]),
            };
            if (_answers == false && state != "alone") facts.Add(new(string.Empty, _desk.Words["tax-link.not-found", ("name", Name)], FactKind.Warning));
            return facts;
        }
    }

    public override IReadOnlyList<Part> Parts => _known is { IsSupported: true } ? [_steps, _tabs.Part] : [_tabs.Part];

    public override IReadOnlyList<DeskAction> Actions => _known is not { IsSupported: true } known ? [.. Alone, .. _tabs.Actions, Leave] :
    [
        new(_desk.Words["tax-link.check"], DeskKey.F5, CheckAsync) { IsMain = !IsReady },
        .. known.IsTest ? [new(_desk.Words["tax-link.go-live"], DeskKey.F8, () => Forms.GoLiveAsync(known), () => IsReady) { IsMain = IsReady }]
            : Array.Empty<DeskAction>(),
        .. Alone,
        .. _tabs.Actions,
        Leave,
    ];

    internal override Func<Task>? Back => _back;

    /// <summary>A business that sends no invoices goes live too. Real sales need confirmed rates in any case.</summary>
    private IEnumerable<DeskAction> Alone => _known is { IsTest: true } known
        ? [new(_desk.Words["tax-link.go-live-alone", ("name", Name)], DeskKey.F6, () => Forms.GoLiveAloneAsync(known), () => known.AreRatesConfirmed)] : [];

    private DeskAction Leave => new(_desk.Words["back"], DeskKey.Escape, _back);

    private TaxForms Forms => new(_desk, _person, ReadAsync);

    private string Name => _known?.Authority ?? string.Empty;

    private bool IsReady => Enum.GetValues<TaxStep>().All(s => _isDone.GetValueOrDefault(s));

    internal override Task OpenAsync() => CheckAsync();

    internal override Task UpdateAsync(string? type) => type is null or "settings.applied" or "settings.received" ? ReadAsync() : Task.CompletedTask;

    private async Task ReadAsync()
    {
        _known = await _desk.Client.AskAsync(new ReadTaxConnection(), _desk.Session).ConfigureAwait(true);
        Draw(_known);
    }

    private async Task CheckAsync()
    {
        _answers = null;
        await ReadAsync().ConfigureAwait(true);
        if (_known is not { IsSupported: true }) return;
        _answers = await _desk.Client.AskAsync(new CheckTaxService(), _desk.Session).ConfigureAwait(true);

        // Something else can have been read while the program was asked.
        Draw(_known);
    }

    private Task EnterAsync(TaxStep step) => (step, _known) switch
    {
        (TaxStep.Numbers, { } known) => Forms.EnterNumbersAsync(known),
        (TaxStep.Codes, { } known) => Forms.EnterCodesAsync(known),
        _ => Task.CompletedTask,
    };

    private void Draw(TaxConnection known)
    {
        var open = (Numbers: known.Stations.Count(s => s.Registration is null), Codes: known.Categories.Count(c => c.Classification is null));
        _isDone[TaxStep.Numbers] = known.Stations.Count > 0 && open.Numbers == 0;
        _isDone[TaxStep.Codes] = known.Categories.Count > 0 && open.Codes == 0;
        _isDone[TaxStep.Program] = _answers == true;
        _isDone[TaxStep.Rates] = known.AreRatesConfirmed;
        _steps.Fill(
        [
            Describe(TaxStep.Numbers, known.Stations.Count == 0 ? "none" : null, open.Numbers, known.TaxRegistration is null ? "no-business-number" : "business-number"),
            Describe(TaxStep.Codes, known.Categories.Count == 0 ? "none" : null, open.Codes, "do"),
            Describe(TaxStep.Program, _answers is null ? "checking" : null, 0, "do"),
            Describe(TaxStep.Rates, null, 0, "do"),
        ]);
        _tabs.Yield(this, _steps);
        Refresh();
    }

    private Row Describe(TaxStep step, string? special, int open, string next)
    {
        var isDone = _isDone[step];
        var values = new (string, object)[] { ("name", Name), ("count", open), ("number", _known?.TaxRegistration ?? string.Empty) };
        return new Row(_desk.Words[$"tax-link.{step}", values])
        {
            Middle = _desk.Words[$"tax-link.{step}.{special ?? (isDone ? "done" : "open")}", values],
            Detail = _desk.Words[$"tax-link.{step}.{next}", values],
            Tone = isDone ? RowTone.Ready : special == "checking" ? RowTone.None : RowTone.Due,
            Subject = step,
        };
    }
}
