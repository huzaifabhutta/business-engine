namespace App.Printing.Printers;

/// <summary>What somebody has to do something about at a printer.</summary>
public enum PrinterProblem
{
    /// <summary>It cannot be reached: it is off, or its cable is out.</summary>
    Off,

    /// <summary>The paper is used up.</summary>
    NoPaper,

    /// <summary>Its cover is open.</summary>
    Open,

    /// <summary>It reports a fault of its own, such as a jammed knife.</summary>
    Broken,

    /// <summary>The connection was lost, or it stopped answering, in the middle of a print.</summary>
    Interrupted,
}
