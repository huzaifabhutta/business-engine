using App.Desk.Parts;
using App.Site.Health;

namespace App.Desk.Control;

/// <summary>
/// The page of the control panel for the moment when something is wrong. What helps most often comes first. What only technicians need stands at
/// the end: the sandbox, stopping the system, its version and its licence.
/// </summary>
internal sealed class HelpScreen : ControlScreen
{
    private readonly ListPart _rows;
    private readonly SandboxPart _sandbox;

    public HelpScreen(ControlWork work)
        : base(work, ControlPage.Help)
    {
        _rows = new ListPart(Words["desk.control.help"], row => ((HelpStep)row.Subject!).Take()) { Shape = ListShape.Wide, Take = (row, _) => ((HelpStep)row.Subject!).Take() };
        _sandbox = new SandboxPart(Desk, work.MayChange ? () => work.GoAsync(ControlPage.Tax) : null, work.ReadAsync);
    }

    public override IReadOnlyList<Fact> Facts =>
    [
        new(string.Empty, Words["desk.control.help-title"], FactKind.Figure), new(string.Empty, Words["desk.control.help-order"]),
        .. Work.State == SiteState.RunningElsewhere ? [new Fact(string.Empty, Words["desk.state.RunningElsewhere"], FactKind.Hint)] : Array.Empty<Fact>(),
    ];

    protected override IReadOnlyList<Part> Main => Work.Sandbox is null ? [_rows] : [_rows, _sandbox.Part];

    /// <summary>The same as the rows that are shown, for whoever knows the keys. Never more, because the state can change before the page is drawn again.</summary>
    protected override IReadOnlyList<DeskAction> Own =>
        [.. _rows.Rows.Select(r => (HelpStep)r.Subject!).Where(s => s.Key is not null).Select(s => new DeskAction(s.Label!, s.Key!.Value, s.Take) { IsKeyOnly = true })];

    protected override void Fill()
    {
        _rows.Fill(Steps.Select(s => s.Row with { Key = s.Key, Choices = s.Label is { } label ? [new RowChoice(label, string.Empty, true)] : [], Subject = s }));
        if (Work.Sandbox is { } sandbox) _sandbox.Show(sandbox);
    }

    private IEnumerable<HelpStep> Steps
    {
        get
        {
            var technical = Words["desk.control.technical"];
            if (Work.State == SiteState.Running) yield return new("restart", new Row(Words["desk.control.restart"]) { Middle = Words["desk.control.restart-why"] }, Words["desk.control.restart"], DeskKey.F8, Work.Forms.AskToRestartAsync);
            if (Work.State == SiteState.Stopped) yield return new("start", new Row(Words["part.all-stopped"]) { Middle = Words["part.Server.stopped.do"], Tone = RowTone.Late }, Words["desk.control.start"], DeskKey.F6, Work.StartAsync);
            yield return new("report", new Row(Words["desk.control.report"]) { Middle = Words["desk.control.report-why"] }, Words["desk.open"], null, Work.GoToReportAsync);
            if (Work.State == SiteState.Running) yield return new("stop", new Row(Words["desk.control.stop"]) { Middle = Words["desk.control.stop-why"], Group = technical }, Words["desk.control.stop"], DeskKey.F6, Work.Forms.AskToStopAsync);
            foreach (var part in new[] { SitePart.Server, SitePart.Licence })
            {
                if (Work.Describe(part) is not { } row) continue;
                var mayRenew = part == SitePart.Licence && Work.MayRenew;
                yield return new($"{part}", row with { Group = technical }, mayRenew ? Words["desk.control.renew"] : null, null, mayRenew ? Work.RenewLicenceAsync : () => Task.CompletedTask);
            }
        }
    }

    /// <summary>One row, and what a press on it does. The same row stays chosen when the list is made again.</summary>
    /// <param name="Name">What it is, for the program.</param>
    /// <param name="Row">What it says.</param>
    /// <param name="Label">The button, or null if there is nothing to press.</param>
    /// <param name="Key">The key that does the same, if there is one.</param>
    /// <param name="Take">Does it.</param>
    private sealed record HelpStep(string Name, Row Row, string? Label, DeskKey? Key, Func<Task> Take)
    {
        public bool Equals(HelpStep? other) => other?.Name == Name;

        public override int GetHashCode() => Name.GetHashCode(StringComparison.Ordinal);
    }
}
