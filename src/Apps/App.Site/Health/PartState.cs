namespace App.Site.Health;

/// <summary>How one part of the main computer is. It holds no amounts, no customers and no names of people, because anyone at that computer may read it.</summary>
/// <param name="Part">Which part.</param>
/// <param name="Level">How urgent it is.</param>
/// <param name="Code">What exactly it is. The screens have a sentence and the next step for each.</param>
public sealed record PartState(SitePart Part, PartLevel Level, string Code)
{
    /// <summary>Since when, or when it last worked.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>How many printers or invoices it is about.</summary>
    public int? Count { get; init; }

    /// <summary>The address, the printer or the authority that it is about.</summary>
    public string? Name { get; init; }
}
