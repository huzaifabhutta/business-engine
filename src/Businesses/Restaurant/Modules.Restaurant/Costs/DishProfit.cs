namespace Modules.Restaurant.Costs;

/// <summary>What one size of a dish earned. The cost is that of today, also for older sales.</summary>
/// <param name="Net">What guests paid for it, before tax. Extras count too, although nobody types what they cost.</param>
/// <param name="Cost">What the sold ones cost together.</param>
internal sealed record DishProfit(decimal Net, decimal Cost)
{
    public decimal Profit => Net - Cost;

    /// <summary>How much of the price the cost takes, or null if nothing was paid.</summary>
    public decimal? CostPercent => Net > 0 ? decimal.Round(Cost * 100 / Net, 0, MidpointRounding.AwayFromZero) : null;

    /// <summary>Null if nobody knows what the dish costs, because a guess would be worse than nothing.</summary>
    public static DishProfit? Calculate(decimal quantity, decimal net, decimal? costOfOne) =>
        costOfOne is { } cost ? new DishProfit(net, decimal.Round(quantity * cost, 2, MidpointRounding.AwayFromZero)) : null;
}
