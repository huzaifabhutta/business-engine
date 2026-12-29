using App.Printing.Printers;

namespace App.Site.Printing;

/// <summary>A printer, and how it is.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Address">Where it is.</param>
/// <param name="Paper">The name of the paper size.</param>
/// <param name="Problem">What somebody has to do something about, or null.</param>
public sealed record PrinterStatus(string Name, string Address, string Paper, PrinterProblem? Problem);
