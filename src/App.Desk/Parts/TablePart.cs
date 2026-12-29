namespace App.Desk.Parts;

/// <summary>A table to read, such as a report.</summary>
/// <param name="label">What it is called.</param>
public sealed class TablePart(string label) : Part(label)
{
    private const int Page = 20;
    private int _index;

    /// <summary>What the columns are called, and whether they hold numbers.</summary>
    public IReadOnlyList<(string Title, bool IsNumber)> Columns { get; private set; } = [];

    /// <summary>The cells of each row.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; private set; } = [];

    /// <summary>The last row, which adds the others up. Empty if there is none.</summary>
    public IReadOnlyList<string> Totals { get; private set; } = [];

    /// <summary>The row that is marked, so that a person finds it again.</summary>
    public int Index
    {
        get => _index;
        private set => Set(ref _index, value);
    }

    /// <summary>Whether it is shown now.</summary>
    public override bool IsShown => Rows.Count > 0;

    internal void Fill(IReadOnlyList<(string Title, bool IsNumber)> columns, IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<string> totals)
    {
        (Columns, Rows, Totals) = (columns, rows, totals);
        _index = Math.Clamp(_index, 0, Math.Max(0, rows.Count - 1));
        Changed();
    }

    internal override DeskStep? Press(DeskKey key)
    {
        var by = key switch
        {
            DeskKey.Up => -1,
            DeskKey.Down => 1,
            DeskKey.PageUp => -Page,
            DeskKey.PageDown => Page,
            _ => 0,
        };
        return by == 0 ? null : DeskStep.Now(this, () => Index = Math.Clamp(Index + by, 0, Rows.Count - 1));
    }
}
