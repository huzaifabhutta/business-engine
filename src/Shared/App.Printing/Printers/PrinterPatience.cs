namespace App.Printing.Printers;

/// <summary>How long to wait for a printer.</summary>
/// <param name="Connect">For the connection.</param>
/// <param name="Answer">For the answer to a question. Simple printers never answer.</param>
/// <param name="Print">For the print itself.</param>
public sealed record PrinterPatience(TimeSpan Connect, TimeSpan Answer, TimeSpan Print)
{
    /// <summary>For real printers.</summary>
    public static PrinterPatience Usual { get; } = new(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(20));
}
