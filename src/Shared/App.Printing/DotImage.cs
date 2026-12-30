using SkiaSharp;

namespace App.Printing;

/// <summary>A picture of black and white dots, as a printer makes them.</summary>
public sealed class DotImage
{
    private readonly byte[] _dots;

    /// <summary>Creates a picture.</summary>
    /// <param name="width">Dots in a row.</param>
    /// <param name="dots">Row after row, eight dots in a byte, the left one first. A set bit is black.</param>
    public DotImage(int width, byte[] dots)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentNullException.ThrowIfNull(dots);
        Width = width;
        BytesInRow = (width + 7) / 8;
        if (dots.Length % BytesInRow != 0) throw new ArgumentException("The last row is not complete.", nameof(dots));
        _dots = dots;
    }

    /// <summary>Dots in a row.</summary>
    public int Width { get; }

    /// <summary>How many rows there are.</summary>
    public int Height => _dots.Length / BytesInRow;

    /// <summary>How many bytes a row takes.</summary>
    public int BytesInRow { get; }

    /// <summary>Some rows, as the printer needs them.</summary>
    /// <param name="first">The first row.</param>
    /// <param name="count">How many.</param>
    /// <returns>Their bytes.</returns>
    public ReadOnlySpan<byte> Rows(int first, int count) => _dots.AsSpan(first * BytesInRow, count * BytesInRow);

    /// <summary>Whether a dot is black.</summary>
    /// <param name="x">From the left.</param>
    /// <param name="y">From the top.</param>
    /// <returns>True if it is black.</returns>
    public bool IsBlack(int x, int y) => (_dots[(y * BytesInRow) + (x / 8)] & (0x80 >> (x % 8))) != 0;

    /// <summary>The picture as a PNG file, to look at.</summary>
    /// <returns>The bytes of the file.</returns>
    public byte[] ToPng()
    {
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Gray8, SKAlphaType.Opaque);
        var pixels = bitmap.GetPixelSpan();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++) pixels[(y * bitmap.RowBytes) + x] = IsBlack(x, y) ? byte.MinValue : byte.MaxValue;
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Makes every pixel either black or white.</summary>
    internal static DotImage From(SKBitmap bitmap)
    {
        const byte Middle = 144;
        var bytesInRow = (bitmap.Width + 7) / 8;
        var dots = new byte[bytesInRow * bitmap.Height];
        var pixels = bitmap.GetPixelSpan();
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (pixels[(y * bitmap.RowBytes) + x] < Middle) dots[(y * bytesInRow) + (x / 8)] |= (byte)(0x80 >> (x % 8));
            }
        }

        return new DotImage(bitmap.Width, dots);
    }
}
