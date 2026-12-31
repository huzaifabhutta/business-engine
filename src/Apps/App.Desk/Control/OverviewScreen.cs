using App.Desk.Parts;
using App.Site.Health;

namespace App.Desk.Control;

/// <summary>The first page of the control panel. It says in one sentence whether everything works. If not, it says what to do, with one button for it.</summary>
internal sealed class OverviewScreen : ControlScreen
{
    private static readonly (ControlPage Page, SitePart Part)[] Tiles =
        [(ControlPage.Phones, SitePart.Sharing), (ControlPage.Printers, SitePart.Printers), (ControlPage.Tax, SitePart.Tax), (ControlPage.Backup, SitePart.Backup)];

    private readonly ListPart _tiles;

    public OverviewScreen(ControlWork work)
        : base(work, ControlPage.Overview) => _tiles = new ListPart(Words["part.status"], row => OpenAsync((ControlPage)row.Subject!)) { Shape = ListShape.Tiles };

    public override string Title => Words["desk.control"];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (Work.State is not { } state) return [new(string.Empty, Words["desk.starting"])];
            if (state == SiteState.Changing || Work.Status.Count == 0) return [new(string.Empty, Words["desk.state.Changing"], FactKind.Figure)];
            var needs = Work.Needs;
            if (needs.Count == 0) return [new(string.Empty, Words["part.all-good"], FactKind.Figure), new(string.Empty, Words["desk.control.nothing-to-do"])];
            var sum = state == SiteState.Stopped ? Words["part.all-stopped"] : needs.Count == 1 ? Words["desk.control.needs-one"] : Words["desk.control.needs", ("count", needs.Count)];
            return [new(string.Empty, sum, FactKind.Figure), .. needs.Select(p => Work.Describe(p.Part)!).Select(row => new Fact($"{row.Title}: {row.Middle}", row.Detail ?? string.Empty, FactKind.Warning))];
        }
    }

    protected override IReadOnlyList<Part> Main => Work.Status.Count == 0 ? [] : [_tiles];

    protected override IReadOnlyList<DeskAction> Own => Work.State == SiteState.Stopped ? [new(Words["desk.control.start"], DeskKey.F6, Work.StartAsync) { IsMain = true }]
        : Work.Needs.Select(Solve).OfType<DeskAction>().FirstOrDefault() is { } first ? [first] : [];

    protected override void Fill() => _tiles.Fill(Tiles.Select(tile => Work.Find(tile.Part) is { } part ? Describe(tile.Page, part) : null).OfType<Row>());

    private Row Describe(ControlPage page, PartState part)
    {
        var waiting = page == ControlPage.Phones ? Work.Waiting : 0;
        return new Row(Work.NameOf(page))
        {
            Detail = Work.Describe(part.Part)!.Middle,
            Badge = part.Level is PartLevel.Problem or PartLevel.Warning ? Words["desk.control.attention"] : waiting > 0 ? Words["devices.count-waiting", ("count", waiting)] : null,
            Tone = part.Level == PartLevel.Problem ? RowTone.Late : RowTone.Due,
            Subject = page,
        };
    }

    private Task OpenAsync(ControlPage page)
    {
        if (Work.Pages.Contains(page)) return Work.GoAsync(page);
        Desk.Say(Words["desk.control.managers"], isBad: true);
        return Task.CompletedTask;
    }

    /// <summary>The button for a problem, or null if nobody can solve it here.</summary>
    private DeskAction? Solve(PartState part) => part.Part switch
    {
        SitePart.Server when part.Code == "silent" && Work.State == SiteState.Running => new(Words["desk.control.restart"], DeskKey.F8, Work.Forms.AskToRestartAsync) { IsMain = true },
        SitePart.Sharing => Open(ControlPage.Phones),
        SitePart.Printers when Work.MayOpenAll && part.Name is { } printer => new(Words["printers.test"], DeskKey.F5, () => new PrinterForms(Desk, Work.ReadAsync).TestAsync(printer)) { IsMain = true },
        SitePart.Tax when Work.MayOpenAll => Open(ControlPage.Tax),
        SitePart.OnlineCopy => Open(ControlPage.Backup),
        SitePart.Backup when Work.MayBackUp => new(Words["desk.control.back-up"], DeskKey.F5, Work.Forms.AskToBackUpAsync) { IsMain = true },
        SitePart.Licence when Work.MayRenew => new(Words["desk.control.renew"], DeskKey.F5, Work.RenewLicenceAsync) { IsMain = true },
        _ => null,
    };

    private DeskAction Open(ControlPage page) => new(Work.NameOf(page), DeskKey.F5, () => Work.GoAsync(page)) { IsMain = true };
}
