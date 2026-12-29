using System.Text;
using QRCoder;

namespace App.Printing.Layout;

/// <summary>Draws QR codes with whole dots, so that a phone can read them from cheap paper.</summary>
internal static class QrPicture
{
    /// <summary>More does not fit into any code of this kind.</summary>
    public const int MaxBytes = 2_000;

    /// <summary>Draws a code with its white border.</summary>
    /// <param name="content">What it says.</param>
    /// <param name="width">About how wide it should be. It is a little smaller, or larger if the dots would be too small to read.</param>
    /// <param name="most">It is never wider than this.</param>
    /// <returns>The picture, or null if the content does not fit.</returns>
    public static DotImage? Draw(string content, int width, int most)
    {
        const int Smallest = 3;
        if (Encoding.UTF8.GetByteCount(content) > MaxBytes) return null;
        using var generator = new QRCodeGenerator();
        using var code = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);

        // The code comes with a border of 4 squares, which phones need to find it.
        var squares = code.ModuleMatrix;
        var size = Math.Max(Smallest, width / squares.Count);
        if (size * squares.Count > most) return null;
        var side = size * squares.Count;
        var bytesInRow = (side + 7) / 8;
        var dots = new byte[bytesInRow * side];
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                if (squares[y / size][x / size]) dots[(y * bytesInRow) + (x / 8)] |= (byte)(0x80 >> (x % 8));
            }
        }

        return new DotImage(side, dots);
    }
}
