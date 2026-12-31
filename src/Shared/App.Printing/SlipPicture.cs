using System.Globalization;
using App.Printing.Layout;
using App.Printing.Text;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;

namespace App.Printing;

/// <summary>Draws the slip for money that a customer paid towards the balance.</summary>
public static class SlipPicture
{
    private static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;

    /// <summary>Draws a slip.</summary>
    /// <param name="slip">What it says.</param>
    /// <param name="look">The paper and what else belongs to the site.</param>
    /// <returns>The pages. A roll has one.</returns>
    public static IReadOnlyList<DotImage> Draw(PaymentSlip slip, ReceiptLook look) => Draw(slip, look, out _);

    /// <summary>Also tells where each text is.</summary>
    internal static IReadOnlyList<DotImage> Draw(PaymentSlip slip, ReceiptLook look, out IReadOnlyList<PlacedText> texts)
    {
        ArgumentNullException.ThrowIfNull(slip);
        ArgumentNullException.ThrowIfNull(look);
        var (usual, strong, large) = (new TextStyle(look.Paper.TextSize), new TextStyle(look.Paper.TextSize, IsBold: true), new TextStyle(look.Paper.TextSize * 1.4f, IsBold: true));
        using var writer = new PaperWriter(look.Paper, slip.Language == "ur");
        PaperHead.Write(writer, look, slip.Header, Word);
        if (slip.IsTestMode) writer.Stamp(Word("TestMode"), strong);
        writer.Stamp(Word("AccountPayment"), strong);
        if (slip.IsDuplicate)
        {
            writer.Stamp($"{Word("Duplicate")} {slip.CopyNumber.ToString(Numbers)}", strong);
            writer.Pair(slip.IssuedBy, Time(slip.IssuedAt), usual);
        }

        writer.Rule();
        writer.Pair(Word("Customer"), slip.CustomerName, usual, isNumber: false);
        writer.Pair(Word("CompletedAt"), Time(slip.PaidAt), usual);
        writer.Pair(Word("Operator"), slip.Header.OperatorName, usual, isNumber: false);
        if (slip.Reference is { } reference) writer.Pair(Word("Reference"), reference, usual);
        writer.Rule();
        writer.Pair(Word($"{nameof(PaymentMethod)}.{slip.Method}"), Amount(slip.Amount), large);
        writer.Pair(Word("Balance"), Amount(slip.Balance), strong);
        writer.Rule();
        writer.Space(look.Paper.TextSize);
        var pages = writer.Print();
        texts = writer.Texts;
        return pages;

        string Word(string engineName) => slip.Labels.GetValueOrDefault(engineName) ?? look.MoreWords.GetValueOrDefault(engineName) ?? engineName;
        string Time(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, look.Zone).ToString("dd-MM-yyyy HH:mm", Numbers);
    }

    private static string Amount(decimal amount) => $"Rs {amount.ToString(amount % 1 == 0 ? "#,##0" : "#,##0.00", Numbers)}";
}
