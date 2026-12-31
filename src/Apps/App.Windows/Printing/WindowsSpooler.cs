using System.IO;
using System.Runtime.InteropServices;
using App.Printing.Printers;
using App.Updates;
using static App.Windows.Printing.PrintQueues;

namespace App.Windows.Printing;

/// <summary>The printers that are installed in Windows, such as one that is connected by USB. Bytes go to them as they are, without the driver changing them.</summary>
public sealed class WindowsSpooler : ISpooler
{
    // Installed on this computer (2), or connected by the person who is signed in (4).
    private const int EveryKind = 2 | 4;
    private const int NameSize = 3;
    private const int NameLevel = 4;
    private const int StateLevel = 2;
    private const int EntryLevel = 1;

    // Thirteen addresses stand before the attributes of a printer, and five numbers between them and its state (PRINTER_INFO_2).
    private const int AttributesAfter = 13;
    private const int StateAfterAttributes = 5 * sizeof(int);
    private const int WorksOffline = 0x400;

    // The number of the entry and six addresses stand before its state (JOB_INFO_1).
    private const int EntryStateAfter = 7;
    private const int Hold = 1;
    private const int Delete = 5;

    // The entry is not there any more.
    private const int NotFound = 87;

    /// <inheritdoc/>
    public IReadOnlyList<string> List()
    {
        PrintQueues.List(EveryKind, null, NameLevel, [], 0, out var needed, out _);
        if (needed == 0) return [];
        var buffer = GC.AllocateUninitializedArray<byte>(needed, pinned: true);
        if (!PrintQueues.List(EveryKind, null, NameLevel, buffer, needed, out _, out var count)) return [];

        // Each one is two addresses and a number, which takes the room of a third address (PRINTER_INFO_4).
        return [.. Enumerable.Range(0, count).Select(i => Marshal.PtrToStringUni(ReadAddress(buffer, i * NameSize))!)];
    }

    /// <inheritdoc/>
    public PrinterProblem? FindProblem(string printer)
    {
        using var queue = Find(printer);
        if (queue is null) return PrinterProblem.Off;
        Read(queue, StateLevel, [], 0, out var needed);
        if (needed == 0) return PrinterProblem.Off;
        var buffer = new byte[needed];
        if (!Read(queue, StateLevel, buffer, needed, out _)) return PrinterProblem.Off;
        var at = AttributesAfter * nint.Size;
        return (BitConverter.ToInt32(buffer, at) & WorksOffline) != 0 ? PrinterProblem.Off : ReadPrinterState(BitConverter.ToInt32(buffer, at + StateAfterAttributes));
    }

    /// <inheritdoc/>
    public int Add(string printer, ReadOnlyMemory<byte> bytes)
    {
        using var queue = Find(printer) ?? throw Refused();
        var (name, kind) = (Marshal.StringToHGlobalUni(ThisProgram.Product), Marshal.StringToHGlobalUni("RAW"));
        try
        {
            var entry = Start(queue, 1, new Document(name, 0, kind));
            if (entry == 0) throw Refused();
            if (Write(queue, bytes.Span, bytes.Length, out var written) && written == bytes.Length && End(queue)) return entry;
            var problem = Refused();
            Abort(queue);
            throw problem;
        }
        finally
        {
            Marshal.FreeHGlobal(name);
            Marshal.FreeHGlobal(kind);
        }
    }

    /// <inheritdoc/>
    public SpoolerProgress Look(string printer, int entry)
    {
        using var queue = Find(printer);
        if (queue is null) return new SpoolerProgress(false, PrinterProblem.Off);
        return ReadState(queue, entry) is not { } state ? new SpoolerProgress(true, null)
            : new SpoolerProgress((state & (EntryStates.Printed | EntryStates.Complete)) != 0, ReadProblem(state));
    }

    /// <inheritdoc/>
    public bool TakeBack(string printer, int entry)
    {
        using var queue = Find(printer);
        if (queue is null) return false;

        // Held first, so that it cannot begin between the look and the removal.
        var isHeld = ChangeEntry(queue, entry, 0, 0, Hold);
        var hasNothing = isHeld && ReadState(queue, entry) is { } state && (state & (EntryStates.Printing | EntryStates.Printed | EntryStates.Complete)) == 0;
        return ChangeEntry(queue, entry, 0, 0, Delete) && hasNothing;
    }

    private static QueueHandle? Find(string printer)
    {
        if (Open(printer, out var queue, 0)) return queue;
        queue.Dispose();
        return null;
    }

    private static IOException Refused() => new($"Windows did not take it for the printer: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastPInvokeError())}");

    private static nint ReadAddress(byte[] buffer, int index) => MemoryMarshal.Cast<byte, nint>(buffer)[index];

    /// <summary>The state of an entry, or null if it is through and gone.</summary>
    private static EntryStates? ReadState(QueueHandle queue, int entry)
    {
        ReadEntry(queue, entry, EntryLevel, [], 0, out var needed);
        if (needed == 0) return Marshal.GetLastPInvokeError() == NotFound ? null : EntryStates.None;
        var buffer = new byte[needed];
        if (ReadEntry(queue, entry, EntryLevel, buffer, needed, out _)) return (EntryStates)BitConverter.ToInt32(buffer, EntryStateAfter * nint.Size);
        return Marshal.GetLastPInvokeError() == NotFound ? null : EntryStates.None;
    }

    private static PrinterProblem? ReadProblem(EntryStates state) =>
        (state & EntryStates.NoPaper) != 0 ? PrinterProblem.NoPaper
        : (state & EntryStates.Offline) != 0 ? PrinterProblem.Off
        : (state & (EntryStates.Failed | EntryStates.NeedsHelp | EntryStates.Blocked)) != 0 ? PrinterProblem.Broken
        : null;

    /// <summary>The numbers are PRINTER_STATUS_….</summary>
    private static PrinterProblem? ReadPrinterState(int state)
    {
        const int Paused = 0x1, Failed = 0x2, Jam = 0x8, PaperOut = 0x10, PaperProblem = 0x40, Offline = 0x80, NotAvailable = 0x1000, NeedsHelp = 0x100000, Open = 0x400000;
        return (state & Open) != 0 ? PrinterProblem.Open
            : (state & (PaperOut | PaperProblem)) != 0 ? PrinterProblem.NoPaper
            : (state & (Paused | Offline | NotAvailable)) != 0 ? PrinterProblem.Off
            : (state & (Failed | Jam | NeedsHelp)) != 0 ? PrinterProblem.Broken
            : null;
    }

    /// <summary>How an entry is (JOB_STATUS_…).</summary>
    [Flags]
    private enum EntryStates
    {
        /// <summary>It waits.</summary>
        None = 0,

        /// <summary>Something went wrong.</summary>
        Failed = 0x2,

        /// <summary>The printer gets it now.</summary>
        Printing = 0x10,

        /// <summary>The printer cannot be reached.</summary>
        Offline = 0x20,

        /// <summary>There is no paper.</summary>
        NoPaper = 0x40,

        /// <summary>The printer has all of it.</summary>
        Printed = 0x80,

        /// <summary>The driver cannot print it.</summary>
        Blocked = 0x200,

        /// <summary>Somebody has to do something at the printer.</summary>
        NeedsHelp = 0x400,

        /// <summary>The printer has all of it, and may still be printing.</summary>
        Complete = 0x1000,
    }
}
