namespace App.Site.Printing;

/// <summary>Where the jobs of one destination are printed.</summary>
/// <param name="Destination">The name that the module chose.</param>
/// <param name="Printer">The name of the printer.</param>
/// <param name="Since">Older jobs are left alone. Otherwise the first printer of a site would print everything that was ever ordered.</param>
public sealed record DestinationLink(string Destination, string Printer, DateTimeOffset Since);
