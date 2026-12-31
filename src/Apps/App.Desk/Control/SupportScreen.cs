using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Health;
using App.Site.Logs;

namespace App.Desk.Control;

/// <summary>The report for support. People see every line of it before they save it.</summary>
internal sealed class SupportScreen : ControlScreen
{
    private readonly ISiteControl _control;
    private readonly ListPart _lines;
    private IReadOnlyList<(string Name, string Text)> _report = [];
    private bool _isWhole;

    /// <summary>Creates the screen.</summary>
    /// <param name="work">What the pages share.</param>
    /// <param name="control">Reads the logs while the system does not answer.</param>
    public SupportScreen(ControlWork work, ISiteControl control)
        : base(work, ControlPage.Help) => (_control, _lines) = (control, new ListPart(Words["support-file.report"]));

    public override string Title => Words["support-file"];

    public override IReadOnlyList<Fact> Facts =>
    [
        new(string.Empty, Words["support-file.explain"]),
        new(Words["support-file.has"], Words["support-file.has-list"]),
        new(Words["support-file.never"], Words["support-file.never-list"]),
        .. _report.Count > 0 && !_isWhole ? [new Fact(string.Empty, Words["support-file.partly"], FactKind.Warning)] : Array.Empty<Fact>(),
    ];

    protected override IReadOnlyList<Part> Main => _report.Count == 0 ? [] : [_lines];

    protected override IReadOnlyList<DeskAction> Own => [new(Words["support-file.save"], DeskKey.F5, SaveAsync, () => _report.Count > 0) { IsMain = true }];

    internal override Func<Task> Back => () => Work.GoAsync(ControlPage.Help);

    internal override async Task OpenAsync()
    {
        await base.OpenAsync().ConfigureAwait(true);
        var now = Desk.Time.GetUtcNow();
        var since = now - ReadSupportReportHandler.Reach;
        SupportReport? site = null;
        try
        {
            if (Work.MayChange) site = await Desk.Client.AskAsync(new ReadSupportReport(), Desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is NoConnectionException or SiteRefusedException { Code: not Desk.SignedOut })
        {
            // A system that does not run is a good reason for a report.
        }

        IReadOnlyList<ReportedFault> server = site?.Faults ?? await Task.Run(() => _control.ReadFaults(since, Desk.Session), Desk.Session).ConfigureAwait(true);
        var own = await Task.Run(() => Desk.ReadFaults(since, Desk.Session), Desk.Session).ConfigureAwait(true);
        (_isWhole, _report) = (site is not null, SupportText.Write(now, Work.Status, site, server, own));
        _lines.Fill(_report.Select((line, i) => new Row(line.Name) { Detail = line.Text, Subject = i }));
        Show();
    }

    /// <summary>The report stays as it was when it was made.</summary>
    protected override void Fill()
    {
    }

    private Task SaveAsync()
    {
        try
        {
            var place = Desk.SaveFile($"support-{TimeZoneInfo.ConvertTime(Desk.Time.GetUtcNow(), Desk.Time.LocalTimeZone):yyyy-MM-dd-HHmm}.txt", SupportText.ToFile(_report));
            if (place is not null) Desk.Say(Words["support-file.saved", ("name", place)]);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Desk.Say(problem.Message, isBad: true);
        }

        return Task.CompletedTask;
    }
}
