namespace App.Printing.Printers;

/// <summary>The language that nearly all receipt printers understand (ESC/POS). Only the few words that we need.</summary>
internal static class PrinterCode
{
    /// <summary>Rows that are sent together. Small printers have room for about this much.</summary>
    internal const int RowsAtOnce = 128;

    private const byte Escape = 0x1B;
    private const byte Group = 0x1D;

    /// <summary>Forgets what an earlier print left behind.</summary>
    public static ReadOnlyMemory<byte> Start { get; } = new[] { Escape, (byte)'@' };

    /// <summary>Moves the paper past the knife and cuts it. A printer without a knife only moves it.</summary>
    public static ReadOnlyMemory<byte> Cut { get; } = new byte[] { Group, (byte)'V', 66, 40 };

    /// <summary>Opens the drawer at either of the two wires that are in use.</summary>
    public static ReadOnlyMemory<byte> OpenDrawer { get; } = new byte[] { Escape, (byte)'p', 0, 50, 200, Escape, (byte)'p', 1, 50, 200 };

    /// <summary>Asks at once, also while it prints: why does it not go on, and is there paper?</summary>
    public static ReadOnlyMemory<byte> AskNow { get; } = new byte[] { 0x10, 0x04, 2, 0x10, 0x04, 4 };

    /// <summary>Asks in its turn, so the answer comes after everything before it was printed.</summary>
    public static ReadOnlyMemory<byte> AskWhenDone { get; } = new byte[] { Group, (byte)'r', 1 };

    /// <summary>Whether a byte is an answer to <see cref="AskNow"/>.</summary>
    public static bool IsAnswerNow(byte answer) => (answer & 0x93) == 0x12;

    /// <summary>Whether a byte is the answer to <see cref="AskWhenDone"/>.</summary>
    public static bool IsAnswerWhenDone(byte answer) => (answer & 0x90) == 0;

    /// <summary>Reads both answers to <see cref="AskNow"/>.</summary>
    /// <param name="state">The first answer.</param>
    /// <param name="paper">The second answer.</param>
    /// <returns>What is wrong, or null.</returns>
    public static PrinterProblem? FindProblem(byte state, byte paper) =>
        (state & 0x04) != 0 ? PrinterProblem.Open
        : (paper & 0x60) != 0 || (state & 0x20) != 0 ? PrinterProblem.NoPaper
        : (state & 0x40) != 0 ? PrinterProblem.Broken
        : null;

    /// <summary>Everything for one print, in parts.</summary>
    /// <param name="pages">What to print.</param>
    /// <param name="opensDrawer">Whether the drawer opens first.</param>
    /// <returns>The parts, in order.</returns>
    public static IEnumerable<ReadOnlyMemory<byte>> PrintAll(IReadOnlyList<DotImage> pages, bool opensDrawer)
    {
        yield return Start;
        if (opensDrawer) yield return OpenDrawer;
        foreach (var page in pages)
        {
            foreach (var part in Print(page)) yield return part;
            yield return Cut;
        }
    }

    /// <summary>The words that print a picture, in parts.</summary>
    /// <param name="image">The picture.</param>
    /// <returns>The parts, in order.</returns>
    public static IEnumerable<byte[]> Print(DotImage image)
    {
        for (var first = 0; first < image.Height; first += RowsAtOnce)
        {
            var rows = Math.Min(RowsAtOnce, image.Height - first);
            yield return
            [
                Group, (byte)'v', (byte)'0', 0, (byte)image.BytesInRow, (byte)(image.BytesInRow >> 8), (byte)rows, (byte)(rows >> 8),
                .. image.Rows(first, rows),
            ];
        }
    }
}
