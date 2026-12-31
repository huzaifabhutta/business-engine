namespace App.Site.Printing;

/// <summary>A printer that can be connected.</summary>
/// <param name="Address">Where it is, as <see cref="LinkedPrinter"/> has it.</param>
/// <param name="Name">What the main computer calls it. A printer in the network does not say its name.</param>
public sealed record FoundPrinter(string Address, string? Name);
