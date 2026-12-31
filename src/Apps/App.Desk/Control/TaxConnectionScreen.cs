using App.Desk.Parts;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;

namespace App.Desk.Control;

/// <summary>
/// Connects the branch to the tax authority. Whoever looks after the computer enters the numbers and codes and checks the program of the
/// authority. An owner goes live.
/// </summary>
internal sealed class TaxConnectionScreen : ControlScreen
{
    private readonly StaffInfo _person;
    private readonly ListPart _steps;
    private readonly Dictionary<TaxStep, bool> _isDone = [];
    private TaxConnection? _known;
    private bool? _answers;

    /// <summary>Creates the screen.</summary>
    /// <param name="work">What the pages of the control panel share.</param>
    /// <param name="person">Who is signed in.</param>
    public TaxConnectionScreen(ControlWork work, StaffInfo person)
        : base(work, ControlPage.Tax) =>
        (_person, _steps) = (person, new ListPart(Words["tax-link.steps"], row => EnterAsync((TaxStep)row.Subject!)) { Shape = ListShape.Wide });

    public override string Title => _known is null ? base.Title : Words["tax-link", ("name", Name)];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (_known is not { } known) return [new(string.Empty, Words["desk.state.Changing"])];
            if (!known.IsSupported)
            {
                return
                [
                    new(string.Empty, Words["part.Tax.no-program", ("name", Name)], FactKind.Warning),
                    .. known.IsTest && !known.AreRatesConfirmed ? [new(string.Empty, Words["tax-link.Rates.do"])] : Array.Empty<Fact>(),
                    .. known is { IsTest: false, IsConnected: false } ? [new(string.Empty, Words["tax-link.alone-hint", ("name", Name)])] : Array.Empty<Fact>(),
                ];
            }

            var state = !known.IsTest ? known.IsConnected ? "live" : "alone" : IsReady ? "ready" : "test";
            var facts = new List<Fact>
            {
                new(string.Empty, Words[$"tax-link.{state}", ("name", Name)], FactKind.Large), new(string.Empty, Words[$"tax-link.{state}-hint", ("name", Name)]),
            };
            if (_answers == false && state != "alone") facts.Add(new(string.Empty, Words["tax-link.not-found", ("name", Name)], FactKind.Warning));
            return facts;
        }
    }

    protected override IReadOnlyList<Part> Main => _known is { IsSupported: true } ? [_steps] : [];

    protected override IReadOnlyList<DeskAction> Own => _known is not { IsSupported: true } known ? [.. Alone] :
    [
        new(Words["tax-link.check"], DeskKey.F5, CheckAsync) { IsMain = !IsReady },
        .. known.IsTest ? [new(Words["tax-link.go-live"], DeskKey.F8, () => Forms.GoLiveAsync(known), () => IsReady) { IsMain = IsReady }]
            : Array.Empty<DeskAction>(),
        .. Alone,
    ];

    /// <summary>A business that sends no invoices goes live too. Real sales need confirmed rates in any case.</summary>
    private IEnumerable<DeskAction> Alone => _known is { IsTest: true } known
        ? [new(Words["tax-link.go-live-alone", ("name", Name)], DeskKey.F6, () => Forms.GoLiveAloneAsync(known), () => known.AreRatesConfirmed)] : [];

    private TaxForms Forms => new(Desk, _person, ReadConnectionAsync);

    private string Name => _known?.Authority ?? string.Empty;

    private bool IsReady => Enum.GetValues<TaxStep>().All(s => _isDone.GetValueOrDefault(s));

    internal override async Task OpenAsync()
    {
        await base.OpenAsync().ConfigureAwait(true);
        await CheckAsync().ConfigureAwait(true);
    }

    internal override async Task UpdateAsync(string? type)
    {
        await base.UpdateAsync(type).ConfigureAwait(true);
        if (type is null or "settings.applied" or "settings.received") await ReadConnectionAsync().ConfigureAwait(true);
    }

    protected override void Fill()
    {
        if (_known is not { } known) return;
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
    }

    private async Task ReadConnectionAsync()
    {
        _known = await Desk.Client.AskAsync(new ReadTaxConnection(), Desk.Session).ConfigureAwait(true);
        Show();
    }

    private async Task CheckAsync()
    {
        _answers = null;
        await ReadConnectionAsync().ConfigureAwait(true);
        if (_known is not { IsSupported: true }) return;
        _answers = await Desk.Client.AskAsync(new CheckTaxService(), Desk.Session).ConfigureAwait(true);

        Show();
    }

    private Task EnterAsync(TaxStep step) => (step, _known) switch
    {
        (TaxStep.Numbers, { } known) => Forms.EnterNumbersAsync(known),
        (TaxStep.Codes, { } known) => Forms.EnterCodesAsync(known),
        _ => Task.CompletedTask,
    };

    private Row Describe(TaxStep step, string? special, int open, string next)
    {
        var isDone = _isDone[step];
        var values = new (string, object)[] { ("name", Name), ("count", open), ("number", _known?.TaxRegistration ?? string.Empty) };
        return new Row(Words[$"tax-link.{step}", values])
        {
            Middle = Words[$"tax-link.{step}.{special ?? (isDone ? "done" : "open")}", values],
            Detail = Words[$"tax-link.{step}.{next}", values],
            Tone = isDone ? RowTone.Ready : special == "checking" ? RowTone.None : RowTone.Due,
            Subject = step,
        };
    }
}
