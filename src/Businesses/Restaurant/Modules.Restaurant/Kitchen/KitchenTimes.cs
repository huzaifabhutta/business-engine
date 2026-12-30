namespace Modules.Restaurant.Kitchen;

/// <summary>How long a place needed for its tickets.</summary>
internal sealed class KitchenTimes
{
    private readonly decimal[] _minutes;

    /// <param name="minutes">The minutes of each ticket, or null for one that nobody marked as done.</param>
    public KitchenTimes(IEnumerable<decimal?> minutes)
    {
        var all = minutes.ToArray();
        _minutes = [.. all.OfType<decimal>().Order()];
        NotMarked = all.Length - _minutes.Length;
    }

    public int Finished => _minutes.Length;

    public int NotMarked { get; }

    /// <summary>Half of the tickets were done within this time. Null if none was marked as done.</summary>
    public decimal? Usually => Within(50);

    /// <summary>Nine of ten tickets were done within this time.</summary>
    public decimal? NineOfTen => Within(90);

    private decimal? Within(int percent) =>
        Finished == 0 ? null : decimal.Round(_minutes[((Finished * percent) + 99) / 100 - 1], 1, MidpointRounding.AwayFromZero);
}
