namespace App.Desk.Closing;

/// <summary>What was counted already, so that a look at another screen does not lose it.</summary>
internal sealed class CashCounts
{
    private readonly Dictionary<(DateOnly Date, Guid Holder), decimal> _all = [];

    public decimal? Find(DateOnly date, Guid holder) => _all.TryGetValue((date, holder), out var counted) ? counted : null;

    public void Remember(DateOnly date, Guid holder, decimal counted) => _all[(date, holder)] = counted;

    public void Forget() => _all.Clear();
}
