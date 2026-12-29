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
