namespace App.Printing.Printers;

/// <summary>How far a print came.</summary>
public enum PrintOutcome
{
    /// <summary>Nothing was sent, so nothing can be on paper.</summary>
    NotStarted,

    /// <summary>Something was sent, but nobody knows whether it came out.</summary>
    MayHavePrinted,

    /// <summary>It came out.</summary>
    Printed,
}

/// <summary>What happened to a print.</summary>
/// <param name="Outcome">How far it came.</param>
/// <param name="Problem">What is wrong with the printer, or null.</param>
public sealed record PrintResult(PrintOutcome Outcome, PrinterProblem? Problem);
