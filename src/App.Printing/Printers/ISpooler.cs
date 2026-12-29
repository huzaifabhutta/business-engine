namespace App.Printing.Printers;

/// <summary>
/// The printers that this computer knows by a name, such as one that is connected by USB. The computer keeps a queue for each. This is
/// an outside boundary: only the Windows app has one.
/// </summary>
public interface ISpooler
{
    /// <summary>The names of the printers.</summary>
    /// <returns>All of them.</returns>
    IReadOnlyList<string> List();

    /// <summary>What is wrong with a printer.</summary>
    /// <param name="printer">Its name.</param>
    /// <returns>The problem, or null if none is known. A printer that is not there is off.</returns>
    PrinterProblem? FindProblem(string printer);

    /// <summary>Puts bytes into the queue of a printer, as they are.</summary>
    /// <param name="printer">Its name.</param>
    /// <param name="bytes">What the printer gets.</param>
    /// <returns>The number of the entry.</returns>
    /// <exception cref="IOException">The queue did not take it, so nothing of it is printed.</exception>
    int Add(string printer, ReadOnlyMemory<byte> bytes);

    /// <summary>How far an entry is.</summary>
    /// <param name="printer">The name of the printer.</param>
    /// <param name="entry">The number of the entry.</param>
    /// <returns>Its progress.</returns>
    SpoolerProgress Look(string printer, int entry);

    /// <summary>Takes an entry out of the queue, so that it is not printed later when nobody expects it.</summary>
    /// <param name="printer">The name of the printer.</param>
    /// <param name="entry">The number of the entry.</param>
    /// <returns>Whether the printer surely got nothing of it.</returns>
    bool TakeBack(string printer, int entry);
}
