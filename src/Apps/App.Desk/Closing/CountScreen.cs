using App.Desk.Parts;
using App.Desk.Words;

namespace App.Desk.Closing;

/// <summary>
/// How many of each note are in a drawer, or only the total. What was typed stays when someone looks at another page. The expected
/// amount never stands here.
/// </summary>
internal sealed class CountScreen : DeskScreen
{
    private static readonly decimal[] Notes = [5_000, 1_000, 500, 100, 50, 20, 10, 5, 2, 1];
    private readonly DeskWords _words;
    private readonly string _name;
    private readonly string[] _typed;
    private readonly PiecesPart[] _pieces;
    private readonly TextPart _total;
    private readonly Action<decimal> _use;
    private readonly Func<Task> _back;

    /// <param name="desk">The app.</param>
    /// <param name="name">Whose cash it is.</param>
    /// <param name="before">What was counted before, or null.</param>
    /// <param name="typed">How many of each note were typed. It keeps what is typed now.</param>
    /// <param name="use">Gets the counted total.</param>
    /// <param name="back">Goes back to where it began.</param>
    public CountScreen(Desk desk, string name, decimal? before, string[] typed, Action<decimal> use, Func<Task> back)
    {
        (_words, _name, _typed, _use, _back) = (desk.Words, name, typed, use, back);
        _pieces = [.. Notes.Select((n, i) => new PiecesPart($"{_words.Rupees(n)} ×", n, typed[i]) { IsLeftToRight = true, Longest = 5, Typed = Add })];
        _total = new TextPart(_words["cash.counted-total"], before is { } counted ? Amounts.Write(counted) : string.Empty) { IsLeftToRight = true, Longest = 15, Typed = Refresh };
        if (before is null && typed.Any(t => t.Length > 0)) Add();
    }

    /// <summary>How many fields there are to keep.</summary>
    public static int Fields => Notes.Length;

    public override string Title => $"{_words["cash.count"]}: {_name}";

    public override IReadOnlyList<Part> Parts => [.. _pieces, _total];

    public override IReadOnlyList<Fact> Facts =>
    [
        new(_total.Label, Total is { } total ? _words.Rupees(total) : "–", FactKind.Large),
        new(string.Empty, _words["cash.count-hint"], FactKind.Hint),
        new(string.Empty, _words["cash.close-hint"], FactKind.Hint),
    ];

    public override IReadOnlyList<DeskAction> Actions => [new(_words["cash.count-done"], DeskKey.Enter, FinishAsync, () => Total is not null) { IsMain = true }];

    internal override Func<Task> Back => _back;

    private decimal? Total => Amounts.Read(_total.Text);

    /// <summary>The notes stand below each other, so the arrows go from one to the next.</summary>
    internal override DeskStep? PressOther(DeskKey key) => key switch
    {
        DeskKey.Down => DeskStep.Now(this, () => Go(1)),
        DeskKey.Up => DeskStep.Now(this, () => Go(-1)),
        _ => null,
    };

    private void Go(int by)
    {
        var parts = Parts;
        Activate(parts[Math.Clamp(parts.ToList().IndexOf(Active!) + by, 0, parts.Count - 1)]);
    }

    /// <summary>Something that is no number makes no total, so that nobody takes a wrong one for right.</summary>
    private void Add()
    {
        for (var i = 0; i < _pieces.Length; i++) _typed[i] = _pieces[i].Text;
        _total.Text = _pieces.All(p => p.Sum is not null) ? Amounts.Write(_pieces.Sum(p => p.Sum!.Value)) : string.Empty;
        Refresh();
    }

    private Task FinishAsync()
    {
        _use(Total!.Value);
        return _back();
    }
}
