namespace App.Site.Printing;

/// <summary>Which printer somebody chose for the jobs of a destination.</summary>
/// <param name="Destination">The name that the module chose.</param>
/// <param name="Printer">The name of the printer.</param>
public sealed record DestinationChoice(string Destination, string Printer);
