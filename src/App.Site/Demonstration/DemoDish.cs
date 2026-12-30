namespace App.Site.Demonstration;

/// <summary>A dish of the invented menu.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Sizes">Its sizes and their prices.</param>
internal sealed record DemoDish(string Name, params (string? Name, decimal Price)[] Sizes)
{
    /// <summary>Creates a dish with one size.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="price">Its price.</param>
    public DemoDish(string name, decimal price)
        : this(name, (null, price))
    {
    }

    /// <summary>How often guests chose it before the change, compared with 100 for most dishes.</summary>
    public int Early { get; init; } = 100;

    /// <summary>How often they choose it now.</summary>
    public int Late { get; init; } = 100;

    /// <summary>How much of its price goes into it.</summary>
    public int CostPercent { get; init; } = 38;
}
