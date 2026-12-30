namespace App.Desk.Closing;

/// <summary>What was counted already, so that a look at another screen does not lose it.</summary>
internal sealed class CashCounts
{
    private readonly Dictionary<(DateOnly Date, Guid Holder), decimal> _all = [];

    private readonly Dictionary<(DateOnly Date, Guid Holder), string[]> _pieces = [];

    public decimal? Find(DateOnly date, Guid holder) => _all.TryGetValue((date, holder), out var counted) ? counted : null;

    public void Remember(DateOnly date, Guid holder, decimal counted) => _all[(date, holder)] = counted;

    /// <summary>What was typed for each banknote, to go on typing.</summary>
    public string[] PiecesOf(DateOnly date, Guid holder)
    {
        if (!_pieces.TryGetValue((date, holder), out var typed)) _pieces[(date, holder)] = typed = [.. Enumerable.Repeat(string.Empty, CountScreen.Fields)];
        return typed;
    }

    public void Forget()
    {
        _all.Clear();
        _pieces.Clear();
    }
}
