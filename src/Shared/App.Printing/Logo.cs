using SkiaSharp;

namespace App.Printing;

/// <summary>The picture of the business, for the top of a receipt.</summary>
public sealed class Logo
{
    /// <summary>Files that are larger are refused.</summary>
    public const int MaxBytes = 2_000_000;

    private const int MaxSide = 4_000;
    private readonly byte[] _file;

    private Logo(byte[] file) => _file = file;

    /// <summary>Reads a picture file, such as PNG or JPEG.</summary>
    /// <param name="file">The bytes of the file.</param>
    /// <returns>The logo, or null if this is no picture or it is too large.</returns>
    public static Logo? TryRead(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length is 0 or > MaxBytes) return null;

        // The size is read first: a small file can claim to be a huge picture.
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width is < 1 or > MaxSide || codec.Info.Height is < 1 or > MaxSide) return null;
        using var bitmap = SKBitmap.Decode(codec);
        return bitmap is null ? null : new Logo(file);
    }

    /// <summary>Reads the logo of a <see cref="Engine.Contracts.Receipts.ReceiptDesign"/>.</summary>
    /// <param name="text">The file as Base64, or null if there is none.</param>
    /// <returns>The logo, or null. A receipt comes out without it then.</returns>
    public static Logo? TryRead(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var file = new byte[text.Length];
        return Convert.TryFromBase64String(text, file, out var count) ? TryRead(file[..count]) : null;
    }

    /// <summary>Makes it fit, never larger than it is, and turns shades of grey into patterns of dots.</summary>
    internal DotImage Fit(int width, int height)
    {
        using var picture = SKBitmap.Decode(_file);
        var scale = Math.Min(1f, Math.Min((float)width / picture.Width, (float)height / picture.Height));
        var info = new SKImageInfo(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale)), SKColorType.Gray8, SKAlphaType.Opaque);
        using var small = new SKBitmap(info);
        using (var canvas = new SKCanvas(small))
        using (var image = SKImage.FromBitmap(picture))
        {
            // What is transparent stays white.
            canvas.Clear(SKColors.White);
            canvas.DrawImage(image, new SKRect(0, 0, info.Width, info.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        return Dither(small);
    }

    /// <summary>What a dot is too dark or too light is given to its neighbours (Floyd and Steinberg).</summary>
    private static DotImage Dither(SKBitmap grey)
    {
        var bytesInRow = (grey.Width + 7) / 8;
        var dots = new byte[bytesInRow * grey.Height];
        var pixels = grey.GetPixelSpan();
        var (now, next) = (new float[grey.Width + 2], new float[grey.Width + 2]);
        for (var y = 0; y < grey.Height; y++)
        {
            for (var x = 0; x < grey.Width; x++)
            {
                var wanted = pixels[(y * grey.RowBytes) + x] + now[x + 1];
                var isBlack = wanted < 128;
                if (isBlack) dots[(y * bytesInRow) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                var rest = (wanted - (isBlack ? 0 : 255)) / 16;
                now[x + 2] += rest * 7;
                next[x] += rest * 3;
                next[x + 1] += rest * 5;
                next[x + 2] += rest;
            }

            (now, next) = (next, now);
            Array.Clear(next);
        }

        return new DotImage(grey.Width, dots);
    }
}
