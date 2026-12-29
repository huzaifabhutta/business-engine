namespace App.Site.Printing;

/// <summary>A printer of the site.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Address">Where it is, such as "192.168.1.50:9100".</param>
/// <param name="Paper">The name of the paper size, such as "80mm".</param>
public sealed record LinkedPrinter(string Name, string Address, string Paper);
