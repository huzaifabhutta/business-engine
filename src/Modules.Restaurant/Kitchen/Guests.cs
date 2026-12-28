namespace Modules.Restaurant.Kitchen;

/// <summary>Who the food is for.</summary>
/// <param name="Channel">One of <see cref="Orders.Channels"/>.</param>
/// <param name="Table">The name of the table, if they sit at one.</param>
/// <param name="Customer">What to call, if they gave a name.</param>
public sealed record Guests(string Channel, string? Table, string? Customer)
{
    /// <summary>For paper, where nobody can choose a language.</summary>
    /// <returns>The shortest text that is clear.</returns>
    public override string ToString() => Table is not null ? $"Table {Table}" : Customer is null ? Channel : $"{Channel}: {Customer}";
}
