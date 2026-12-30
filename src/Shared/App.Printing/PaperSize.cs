namespace App.Printing;

/// <summary>What fits on the paper of a printer, in dots. A receipt printer has 8 dots in a millimetre.</summary>
/// <param name="Name">For settings, such as "80mm".</param>
/// <param name="Width">Dots in a row.</param>
/// <param name="Margin">Dots that stay empty on each side.</param>
/// <param name="TextSize">The height of usual letters.</param>
/// <param name="PageHeight">How many rows a page has, or null for a roll, which is as long as the receipt.</param>
public sealed record PaperSize(string Name, int Width, int Margin, int TextSize, int? PageHeight)
{
    /// <summary>A roll of 58 mm, of which 48 mm can be printed on.</summary>
    public static PaperSize Narrow { get; } = new("58mm", 384, 2, 21, null);

    /// <summary>A roll of 80 mm, of which 72 mm can be printed on.</summary>
    public static PaperSize Wide { get; } = new("80mm", 576, 4, 24, null);

    /// <summary>A sheet of 210 × 297 mm.</summary>
    public static PaperSize A4 { get; } = new("A4", 1680, 140, 30, 2376);

    /// <summary>All sizes.</summary>
    public static IReadOnlyList<PaperSize> All { get; } = [Narrow, Wide, A4];
}
