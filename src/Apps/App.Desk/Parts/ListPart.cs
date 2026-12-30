namespace App.Desk.Parts;

/// <summary>A list, of which one row is chosen.</summary>
/// <param name="label">What it is called.</param>
/// <param name="open">What Enter or a click does with a row. Without it, choosing is all there is.</param>
public sealed class ListPart(string label, Func<Row, Task>? open = null) : Part(label)
{
    private IReadOnlyList<Row> _rows = [];
    private int _index;

    /// <summary>All rows.</summary>
    public IReadOnlyList<Row> Rows => _rows;

    /// <summary>The chosen row, or null if there is none.</summary>
    public Row? Chosen => _index < _rows.Count ? _rows[_index] : null;

    /// <summary>How a window draws it.</summary>
    public ListShape Shape { get; init; }

    /// <summary>How many rows stand beside each other. The window tells, so that Up and Down go where the eye expects.</summary>
    public int Columns { get; set; } = 1;

    /// <summary>The drawings in which the rows stand, one for each group. Empty in other lists.</summary>
    public IReadOnlyList<PlanPage> Pages { get; private set; } = [];

    /// <summary>The open drawing, which is the one with the chosen row.</summary>
    public PlanPage? Page => Chosen is { } chosen ? Pages.FirstOrDefault(p => p.Name == chosen.Group) : null;

    /// <summary>What there is to know about all rows together, such as how many are free.</summary>
    public string? Summary { get; internal set; }

    /// <summary>What to say when there is nothing.</summary>
    public string? WhenEmpty { get; init; }

    /// <summary>Whether it is shown now.</summary>
    public override bool IsShown => _rows.Count > 0 || WhenEmpty is not null;

    /// <summary>The key that opens a row. A list to switch things on and off uses another one than Enter.</summary>
    public DeskKey OpensWith { get; init; } = DeskKey.Enter;

    /// <summary>The key that also leads to what the rows do, if there is one.</summary>
    public DeskKey? Key { get; init; }

    /// <summary>Whether a first click only chooses a row, and one on the chosen row opens it.</summary>
    public bool IsChosenFirst { get; init; }

    /// <summary>What a press on one of the choices of a row does.</summary>
    internal Func<Row, RowChoice, Task>? Take { get; init; }

    /// <summary>Runs after another row was chosen.</summary>
    internal Action? Moved { get; set; }

    /// <summary>Shows other rows. The same one stays chosen if it is still there.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="pages">The drawings in which they stand.</param>
    internal void Fill(IEnumerable<Row> rows, IReadOnlyList<PlanPage>? pages = null)
    {
        Pages = pages ?? [];
        var subject = Chosen?.Subject;
        _rows = [.. rows];
        var same = subject is null ? -1 : Find(r => subject.Equals(r.Subject));
        _index = same >= 0 ? same : Math.Clamp(_index, 0, Math.Max(0, _rows.Count - 1));
        Changed();
    }

    /// <summary>Chooses the first row for which something is true. If there is none, nothing changes.</summary>
    internal void Choose(Func<Row, bool> isRight)
    {
        if (Find(isRight) is >= 0 and var index) Move(index);
    }

    /// <summary>Opens another drawing.</summary>
    /// <param name="page">The drawing.</param>
    public void Show(PlanPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (Chosen?.Group != page.Name) Choose(r => r.Group == page.Name);
    }

    /// <summary>What a click on a row does.</summary>
    /// <param name="row">The row.</param>
    /// <param name="wasActive">Whether keys worked on this list before the click.</param>
    internal DeskStep Click(Row row, bool wasActive = true) => new((this, OpensWith), () =>
    {
        // It can be gone since the finger went down.
        var index = Find(r => ReferenceEquals(r, row));
        if (index < 0 && row.Subject is { } subject) index = Find(r => subject.Equals(r.Subject));
        if (index < 0) return Task.CompletedTask;
        var wasChosen = index == _index && wasActive;
        Move(index);
        if (IsChosenFirst && !wasChosen) return Task.CompletedTask;
        return open?.Invoke(_rows[index]) ?? Task.CompletedTask;
    });

    /// <summary>What a press on one of the choices of a row does.</summary>
    internal DeskStep Click(Row row, RowChoice choice) => new((this, OpensWith), () =>
    {
        // What is for sale can have changed since the finger went down.
        if (Find(r => row.Subject?.Equals(r.Subject) == true) is not (>= 0 and var index)) return Task.CompletedTask;
        Move(index);
        return _rows[index].Choices.FirstOrDefault(c => Equals(c.Subject, choice.Subject)) is { IsEnabled: true } now
            ? Take?.Invoke(_rows[index], now) ?? Task.CompletedTask
            : Task.CompletedTask;
    });

    internal override DeskStep? Press(DeskKey key)
    {
        if (Chosen is not { } chosen) return null;
        if (key == OpensWith) return open is null ? null : new DeskStep((this, key), () => open(chosen));
        int? target = key switch
        {
            DeskKey.Up when Shape == ListShape.Plan => FindBeside(0, -1),
            DeskKey.Down when Shape == ListShape.Plan => FindBeside(0, 1),
            DeskKey.Left when Shape == ListShape.Plan => FindBeside(-1, 0),
            DeskKey.Right when Shape == ListShape.Plan => FindBeside(1, 0),
            DeskKey.Up when Shape is not (ListShape.Tabs or ListShape.Totals) => FindLine(-1),
            DeskKey.Down when Shape is not (ListShape.Tabs or ListShape.Totals) => FindLine(1),
            DeskKey.Left when Shape is not (ListShape.Rows or ListShape.Rail) => _index - 1,
            DeskKey.Right when Shape is not (ListShape.Rows or ListShape.Rail) => _index + 1,
            DeskKey.PageUp => FindGroup(-1),
            DeskKey.PageDown => FindGroup(1),
            _ => null,
        };
        return target is { } index ? DeskStep.Now(this, () => Move(index)) : null;
    }

    /// <summary>The row above or below. Each group begins on a line of its own.</summary>
    private int FindLine(int by)
    {
        var (start, end) = GroupOf(_index);
        var column = (_index - start) % Columns;
        if (by > 0)
        {
            if (_index + Columns < end) return _index + Columns;
            if (_index - column + Columns < end) return end - 1;
            return end == _rows.Count ? _index : Math.Min(end + column, GroupOf(end).End - 1);
        }

        if (_index - Columns >= start) return _index - Columns;
        if (start == 0) return _index;
        var before = GroupOf(start - 1);
        var lastLine = before.Start + ((before.End - 1 - before.Start) / Columns * Columns);
        return Math.Min(lastLine + column, before.End - 1);
    }

    /// <summary>What stands nearest in one direction. What lies far to the side of that way counts double.</summary>
    private int FindBeside(int across, int down)
    {
        var (start, end) = GroupOf(_index);
        var (fromX, fromY) = MiddleOf(_index, start);
        var (best, shortest) = (_index, double.MaxValue);
        for (var i = start; i < end; i++)
        {
            var (x, y) = MiddleOf(i, start);
            var (dx, dy) = (x - fromX, y - fromY);
            var ahead = (dx * across) + (dy * down);
            var way = ahead + (2 * Math.Abs((dx * down) + (dy * across)));
            if (ahead > 0 && way < shortest) (best, shortest) = (i, way);
        }

        return best;
    }

    /// <summary>What found no place in the drawing stands below it, in lines.</summary>
    private (double X, double Y) MiddleOf(int index, int start)
    {
        if (_rows[index].Spot is { } spot) return (spot.X + (spot.Width / 2), spot.Y + (spot.Height / 2));
        var before = 0;
        for (var i = start; i < index; i++) if (_rows[i].Spot is null) before++;
        var (width, height) = Page is { } page ? (page.Width, page.Height) : (Columns, 1);
        return (((before % Columns) + 0.5) * width / Columns, height * (1 + (((before / Columns) + 0.5) / 4)));
    }

    private int? FindGroup(int by)
    {
        var (start, end) = GroupOf(_index);
        if (start == 0 && end == _rows.Count) return null;
        if (by > 0) return end == _rows.Count ? _index : end;
        return start == 0 ? 0 : GroupOf(start - 1).Start;
    }

    private (int Start, int End) GroupOf(int index)
    {
        var (start, end) = (index, index + 1);
        while (start > 0 && _rows[start - 1].Group == _rows[index].Group) start--;
        while (end < _rows.Count && _rows[end].Group == _rows[index].Group) end++;
        return (start, end);
    }

    private int Find(Func<Row, bool> isRight)
    {
        for (var i = 0; i < _rows.Count; i++) if (isRight(_rows[i])) return i;
        return -1;
    }

    private void Move(int index)
    {
        index = Math.Clamp(index, 0, _rows.Count - 1);
        if (index == _index) return;
        _index = index;
        Changed(nameof(Chosen));
        Moved?.Invoke();
    }
}
