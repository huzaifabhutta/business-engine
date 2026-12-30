namespace App.Printing.Printers;

/// <summary>A printer, however it is connected. It never throws because of a printer: what went wrong is in the result.</summary>
public interface IPrinter
{
    /// <summary>Prints pages. Only one print may run at a time.</summary>
    /// <param name="pages">What to print. None if only the drawer is to be opened.</param>
    /// <param name="opensDrawer">Whether the cash drawer opens first.</param>
    /// <param name="beforeStart">Called when the printer is ready, just before anything can come out. If it fails, nothing is printed.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>What happened.</returns>
    Task<PrintResult> PrintAsync(IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel);
}
