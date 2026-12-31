using App.Printing.Layout;
using App.Printing.Text;
using Engine.Contracts.Receipts;

namespace App.Printing;

/// <summary>What stands at the top of everything that a customer gets.</summary>
internal static class PaperHead
{
    /// <summary>Writes the logo and the business.</summary>
    /// <param name="writer">The paper.</param>
    /// <param name="look">The paper and what else belongs to the site.</param>
    /// <param name="header">The business.</param>
    /// <param name="word">Finds a word by its engine name.</param>
    public static void Write(PaperWriter writer, ReceiptLook look, ReceiptHeader header, Func<string, string> word)
    {
        var (usual, small) = (new TextStyle(look.Paper.TextSize), new TextStyle(look.Paper.TextSize * 0.85f));
        if (look.Logo is { } logo)
        {
            writer.Picture(logo.Fit((int)(writer.Width * 0.6f), look.Paper.TextSize * 6));
            writer.Space(look.Paper.TextSize / 3f);
        }

        writer.Centre(header.BusinessName, new TextStyle(look.Paper.TextSize * 1.4f, IsBold: true));
        writer.Centre(header.SiteName, usual);
        if (!string.IsNullOrWhiteSpace(header.Address)) writer.Centre(header.Address, small);
        if (header.TaxRegistration is { } registration) writer.Centre($"{word("TaxRegistration")} {registration}", small);
        writer.Space(look.Paper.TextSize / 3f);
    }
}
