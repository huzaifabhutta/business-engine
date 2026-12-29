namespace App.Printing.Printers;

/// <summary>How far something in the queue of a printer is.</summary>
/// <param name="IsDone">Whether the printer has all of it.</param>
/// <param name="Problem">Why it does not go on, or null.</param>
public sealed record SpoolerProgress(bool IsDone, PrinterProblem? Problem);
