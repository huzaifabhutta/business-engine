using System.Globalization;
using App.Printing.Layout;
using App.Printing.Text;

namespace App.Printing;

/// <summary>Draws a page that shows whether a printer works, and whether the paper size is right.</summary>
public static class TestPicture
{
    /// <summary>In both languages, because the paper does not know who reads it.</summary>
    internal const string Title = "TEST · ٹیسٹ";

    /// <summary>Draws the page.</summary>
    /// <param name="printer">What people call the printer.</param>
    /// <param name="paper">What fits on the paper.</param>
    /// <param name="now">The time at the site.</param>
    /// <returns>The pages. A roll has one.</returns>
    public static IReadOnlyList<DotImage> Draw(string printer, PaperSize paper, DateTimeOffset now) => Draw(printer, paper, now, out _);

    /// <summary>Also tells where each text is.</summary>
    internal static IReadOnlyList<DotImage> Draw(string printer, PaperSize paper, DateTimeOffset now, out IReadOnlyList<PlacedText> texts)
    {
        ArgumentNullException.ThrowIfNull(paper);
        var (usual, large) = (new TextStyle(paper.TextSize), new TextStyle(paper.TextSize * 1.5f, IsBold: true));
        using var writer = new PaperWriter(paper, isRightToLeft: false);
        writer.Stamp(Title, large);
        writer.Centre(printer, large);
        writer.Pair(paper.Name, now.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture), usual);

        // Both ends of the line must be on the paper. If one is missing, the wrong size was chosen.
        writer.Rule();
        writer.Pair("|<", ">|", usual);
        writer.Rule();
        writer.Centre("Printer test successful.", usual);
        writer.Centre("پرنٹر کی جانچ کامیاب رہی۔", usual);
        writer.Space(paper.TextSize);
        var pages = writer.Print();
        texts = writer.Texts;
        return pages;
    }
}
