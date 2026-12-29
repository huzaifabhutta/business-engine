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

    /// <summary>What to say when there is nothing.</summary>
    public string? WhenEmpty { get; init; }

    /// <summary>Whether it is shown now.</summary>
    public override bool IsShown => _rows.Count > 0 || WhenEmpty is not null;

    /// <summary>The key that opens a row. A list to switch things on and off uses another one than Enter.</summary>
    public DeskKey OpensWith { get; init; } = DeskKey.Enter;

    /// <summary>Runs after another row was chosen.</summary>
    internal Action? Moved { get; set; }

    /// <summary>Shows other rows. The same one stays chosen if it is still there.</summary>
    internal void Fill(IEnumerable<Row> rows)
    {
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

    /// <summary>What a click on a row does.</summary>
    internal DeskStep Click(Row row) => new((this, OpensWith), () =>
    {
        // It can be gone since the finger went down.
        var index = Find(r => ReferenceEquals(r, row));
        if (index < 0 && row.Subject is { } subject) index = Find(r => subject.Equals(r.Subject));
        if (index < 0) return Task.CompletedTask;
        Move(index);
        return open?.Invoke(_rows[index]) ?? Task.CompletedTask;
    });

    internal override DeskStep? Press(DeskKey key)
    {
        if (Chosen is not { } chosen) return null;
        if (key == OpensWith) return open is null ? null : new DeskStep((this, key), () => open(chosen));
        int? target = key switch
        {
            DeskKey.Up when Shape != ListShape.Tabs => FindLine(-1),
            DeskKey.Down when Shape != ListShape.Tabs => FindLine(1),
            DeskKey.Left when Shape != ListShape.Rows => _index - 1,
            DeskKey.Right when Shape != ListShape.Rows => _index + 1,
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
