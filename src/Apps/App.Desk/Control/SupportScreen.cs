using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Health;
using App.Site.Logs;

namespace App.Desk.Control;

/// <summary>The report for support. People see every line of it before they save it.</summary>
/// <param name="desk">The app.</param>
/// <param name="control">Reads the logs while the server does not answer.</param>
/// <param name="parts">The state of the parts, as the page before showed it.</param>
/// <param name="mayAsk">Whether the person who is signed in may ask the server.</param>
/// <param name="tabs">The tabs that this person can open.</param>
/// <param name="go">Opens another one.</param>
internal sealed class SupportScreen(Desk desk, ISiteControl control, IReadOnlyList<PartState> parts, bool mayAsk, IReadOnlyList<ControlTab> tabs, Func<ControlTab, Task> go) : DeskScreen
{
    private readonly ListPart _lines = new(desk.Words["support-file.report"]);
    private readonly ControlTabs _tabs = new(desk, ControlTab.Support, go);
    private IReadOnlyList<(string Name, string Text)> _report = [];
    private bool _isWhole;

    public override string Title => desk.Words["support-file"];

    public override IReadOnlyList<Fact> Facts =>
    [
        new(string.Empty, desk.Words["support-file.explain"]),
        new(desk.Words["support-file.has"], desk.Words["support-file.has-list"]),
        new(desk.Words["support-file.never"], desk.Words["support-file.never-list"]),
        .. _report.Count > 0 && !_isWhole ? [new Fact(string.Empty, desk.Words["support-file.partly"], FactKind.Warning)] : Array.Empty<Fact>(),
    ];

    public override IReadOnlyList<Part> Parts => _report.Count == 0 ? [_tabs.Part] : [_lines, _tabs.Part];

    public override IReadOnlyList<DeskAction> Actions =>
        [new(desk.Words["support-file.save"], DeskKey.F5, SaveAsync, () => _report.Count > 0) { IsMain = true }, .. _tabs.Actions, new(desk.Words["back"], DeskKey.Escape, LeaveAsync)];

    internal override Func<Task>? Back => LeaveAsync;

    private Task LeaveAsync() => go(ControlTab.Status);

    internal override async Task OpenAsync()
    {
        _tabs.Show(tabs);
        var now = desk.Time.GetUtcNow();
        var since = now - ReadSupportReportHandler.Reach;
        SupportReport? site = null;
        try
        {
            if (mayAsk) site = await desk.Client.AskAsync(new ReadSupportReport(), desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is NoConnectionException or SiteRefusedException { Code: not Desk.SignedOut })
        {
            // A server that does not run is a good reason for a report.
        }

        IReadOnlyList<ReportedFault> server = site?.Faults ?? await Task.Run(() => control.ReadFaults(since, desk.Session), desk.Session).ConfigureAwait(true);
        var own = await Task.Run(() => desk.ReadFaults(since, desk.Session), desk.Session).ConfigureAwait(true);
        (_isWhole, _report) = (site is not null, SupportText.Write(now, parts, site, server, own));
        _lines.Fill(_report.Select((line, i) => new Row(line.Name) { Detail = line.Text, Subject = i }));
        _tabs.Yield(this, _lines);
        Refresh();
    }

    private Task SaveAsync()
    {
        try
        {
            var place = desk.SaveFile($"support-{TimeZoneInfo.ConvertTime(desk.Time.GetUtcNow(), desk.Time.LocalTimeZone):yyyy-MM-dd-HHmm}.txt", SupportText.ToFile(_report));
            if (place is not null) desk.Say(desk.Words["support-file.saved", ("name", place)]);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            desk.Say(problem.Message, isBad: true);
        }

        return Task.CompletedTask;
    }
}
