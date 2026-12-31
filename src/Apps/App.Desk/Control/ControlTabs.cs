using App.Desk.Parts;

namespace App.Desk.Control;

/// <summary>The line with the tabs, which is the same on every page of the control panel.</summary>
internal sealed class ControlTabs
{
    private readonly Desk _desk;
    private readonly ControlTab _open;
    private readonly Func<ControlTab, Task> _go;
    private bool _hasYielded;

    /// <summary>Creates the line.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="open">The tab that is open.</param>
    /// <param name="go">Opens another one.</param>
    public ControlTabs(Desk desk, ControlTab open, Func<ControlTab, Task> go)
    {
        (_desk, _open, _go) = (desk, open, go);
        Part = new ListPart(desk.Words["desk.control.tabs"], row => row.Subject is ControlTab tab && tab != _open ? _go(tab) : Task.CompletedTask) { Shape = ListShape.Tabs };
    }

    /// <summary>The tabs.</summary>
    public ListPart Part { get; }

    /// <summary>A key for each of the others.</summary>
    public IEnumerable<DeskAction> Actions => Part.Rows.Where(r => r is { Key: not null, Subject: ControlTab tab } && tab != _open)
        .Select(r => new DeskAction(r.Title, r.Key!.Value, () => _go((ControlTab)r.Subject!)) { IsKeyOnly = true });

    /// <summary>Shows the tabs that this person can open at present.</summary>
    /// <param name="tabs">Which.</param>
    /// <param name="waiting">How many devices wait for somebody.</param>
    public void Show(IEnumerable<ControlTab> tabs, int waiting = 0)
    {
        var isFirst = Part.Rows.Count == 0;
        Part.Fill(tabs.Select(tab => new Row(_desk.Words[NameOf(tab)])
        {
            Detail = tab == ControlTab.Devices && waiting > 0 ? _desk.Words["devices.count-waiting", ("count", waiting)] : null,
            Key = tab switch { ControlTab.Devices => DeskKey.ControlD, ControlTab.Tax => DeskKey.F7, ControlTab.Support => DeskKey.ControlH, _ => null },
            IsOn = tab == _open,
            Subject = tab,
        }));
        if (isFirst) Part.Choose(r => r.Subject is ControlTab tab && tab == _open);
    }

    /// <summary>Keys begin in what the page is about, and not in the tabs. Later they stay where the person went.</summary>
    /// <param name="page">The page.</param>
    /// <param name="main">What it is about.</param>
    public void Yield(DeskScreen page, Part main)
    {
        if (_hasYielded || !main.IsShown || !page.Parts.Contains(main)) return;
        _hasYielded = true;
        if (ReferenceEquals(page.Active, Part)) page.Activate(main);
    }

    private static string NameOf(ControlTab tab) => tab switch
    {
        ControlTab.Devices => "devices",
        ControlTab.Tax => "part.Tax",
        ControlTab.Support => "support-file",
        _ => "part.status",
    };
}
