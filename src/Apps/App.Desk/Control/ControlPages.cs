using App.Desk.Parts;

namespace App.Desk.Control;

/// <summary>The names of the pages at the edge, which are the same on every page of the control panel.</summary>
internal sealed class ControlPages
{
    private readonly ControlWork _work;
    private readonly ControlPage _open;
    private bool _hasYielded;

    /// <summary>Creates the names.</summary>
    /// <param name="work">What the pages share.</param>
    /// <param name="open">The page that is open.</param>
    public ControlPages(ControlWork work, ControlPage open)
    {
        (_work, _open) = (work, open);
        Part = new ListPart(work.Desk.Words["desk.control.tabs"], row => work.GoAsync((ControlPage)row.Subject!)) { Shape = ListShape.Rail };
    }

    /// <summary>The names.</summary>
    public ListPart Part { get; }

    /// <summary>A key for each of the others.</summary>
    public IEnumerable<DeskAction> Actions => Part.Rows.Where(r => r is { Key: not null, Subject: ControlPage page } && page != _open)
        .Select(r => new DeskAction(r.Title, r.Key!.Value, () => _work.GoAsync((ControlPage)r.Subject!)) { IsKeyOnly = true });

    /// <summary>Shows the pages that this person can open at present.</summary>
    public void Show()
    {
        var isFirst = Part.Rows.Count == 0;
        Part.Fill(_work.Pages.Select(page => new Row(_work.NameOf(page))
        {
            Detail = page == ControlPage.Phones && _work.Waiting is > 0 and var waiting ? _work.Desk.Words["devices.count-waiting", ("count", waiting)] : null,
            Key = page switch
            {
                ControlPage.Phones => DeskKey.ControlD,
                ControlPage.Printers => DeskKey.ControlP,
                ControlPage.Tax => DeskKey.F7,
                ControlPage.Backup => DeskKey.ControlB,
                ControlPage.Help => DeskKey.ControlH,
                _ => null,
            },
            IsOn = page == _open,
            Subject = page,
        }));
        if (isFirst) Part.Choose(r => r.Subject is ControlPage page && page == _open);
    }

    /// <summary>Keys begin in what the page is about, and not at the edge. Later they stay where the person went.</summary>
    /// <param name="page">The page.</param>
    /// <param name="main">What it is about.</param>
    public void Yield(DeskScreen page, Part? main)
    {
        if (_hasYielded || main is not { IsShown: true }) return;
        _hasYielded = true;
        if (ReferenceEquals(page.Active, Part)) page.Activate(main);
    }
}
