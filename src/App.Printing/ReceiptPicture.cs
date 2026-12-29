using System.Globalization;
using App.Printing.Layout;
using App.Printing.Text;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;

namespace App.Printing;

/// <summary>Draws a receipt. What it says comes from the engine, how it looks is decided here.</summary>
public static class ReceiptPicture
{
    private static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;

    /// <summary>Draws a receipt.</summary>
    /// <param name="receipt">What it says.</param>
    /// <param name="paper">What fits on the paper.</param>
    /// <param name="zone">The time zone of the site.</param>
    /// <param name="moreWords">Words for the notes of modules, by engine name. The words of the receipt itself come first.</param>
    /// <returns>The pages. A roll has one.</returns>
    public static IReadOnlyList<DotImage> Draw(
        Receipt receipt, PaperSize paper, TimeZoneInfo zone, IReadOnlyDictionary<string, string> moreWords) => Draw(receipt, paper, zone, moreWords, out _);

    /// <summary>Also tells where each text is.</summary>
    internal static IReadOnlyList<DotImage> Draw(
        Receipt receipt, PaperSize paper, TimeZoneInfo zone, IReadOnlyDictionary<string, string> moreWords, out IReadOnlyList<PlacedText> texts)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(paper);
        using var writer = new PaperWriter(paper, receipt.Language == "ur");
        new Writing(receipt, paper, zone, moreWords, writer).Write();
        var pages = writer.Print();
        texts = writer.Texts;
        return pages;
    }

    /// <summary>1234.5 becomes 1,234.50.</summary>
    private static string Amount(decimal amount) => amount.ToString("#,##0.00", Numbers);

    private static string Count(decimal number) => number.ToString("0.###", Numbers);

    private sealed class Writing(
        Receipt receipt, PaperSize paper, TimeZoneInfo zone, IReadOnlyDictionary<string, string> moreWords, PaperWriter writer)
    {
        private readonly TextStyle _usual = new(paper.TextSize);
        private readonly TextStyle _small = new(paper.TextSize * 0.85f);
        private readonly TextStyle _strong = new(paper.TextSize, IsBold: true);
        private readonly TextStyle _large = new(paper.TextSize * 1.4f, IsBold: true);

        public void Write()
        {
            WriteHeader();
            WriteStamps();
            WriteFacts();
            if (paper.PageHeight is null) WriteLines();
            else WriteTable();
            WriteTotals();
            WriteTax();
        }

        private void WriteHeader()
        {
            writer.Centre(receipt.Header.BusinessName, _large);
            writer.Centre(receipt.Header.SiteName, _usual);
            if (!string.IsNullOrWhiteSpace(receipt.Header.Address)) writer.Centre(receipt.Header.Address, _small);
            if (receipt.Header.TaxRegistration is { } registration) writer.Centre($"{Word("TaxRegistration")} {registration}", _small);
            writer.Space(paper.TextSize / 3f);
        }

        private void WriteStamps()
        {
            if (receipt.IsTestMode) writer.Stamp(Word("TestMode"), _strong);
            if (receipt.Kind == DocumentKind.CreditNote) writer.Stamp(Word("CreditNote"), _strong);
            if (!receipt.IsDuplicate) return;
            writer.Stamp($"{Word("Duplicate")} {receipt.CopyNumber.ToString(Numbers)}", _strong);
            writer.Pair(receipt.IssuedBy, Time(receipt.IssuedAt), _small);
        }

        private void WriteFacts()
        {
            writer.Rule();
            writer.Pair(Word("InvoiceNumber"), receipt.InvoiceNumber, _usual);
            writer.Pair(Word("CompletedAt"), Time(receipt.CompletedAt), _usual);
            writer.Pair(Word("Operator"), receipt.Header.OperatorName, _usual, isNumber: false);
            foreach (var note in receipt.Notes) writer.Pair(Word(note.Label), note.Value, _usual, isNumber: false);
            writer.Rule();
        }

        /// <summary>A roll is too narrow for columns, so quantity and price stand below the name.</summary>
        private void WriteLines()
        {
            foreach (var line in receipt.Lines)
            {
                writer.Pair(line.Name, Amount(line.Total - line.Tax), _usual);
                var price = $"{Count(line.Quantity)} × {Amount(line.UnitPrice)}";
                if (line.Discount == 0) writer.Row(new Cell(price, _small, 1, Side.Start, IsNumber: true));
                else writer.Row(new Cell(price, _small, 1, Side.Start, IsNumber: true), new Cell($"{Word("Discount")} {Amount(line.Discount)}", _small, 1, Side.End));
            }
        }

        private void WriteTable()
        {
            WriteColumns(Word("Item"), Word("Quantity"), Word("UnitPrice"), Word("Discount"), Word("Net"), _strong, areNumbers: false);
            writer.Rule(1);
            foreach (var line in receipt.Lines)
            {
                WriteColumns(
                    line.Name, Count(line.Quantity), Amount(line.UnitPrice), line.Discount == 0 ? "-" : Amount(line.Discount), Amount(line.Total - line.Tax),
                    _usual, areNumbers: true);
            }
        }

        private void WriteColumns(string item, string quantity, string price, string discount, string net, TextStyle style, bool areNumbers) => writer.Row(
            new Cell(item, style, 4, Side.Start), new Cell(quantity, style, 1, Side.End, areNumbers), new Cell(price, style, 1.6f, Side.End, areNumbers),
            new Cell(discount, style, 1.6f, Side.End, areNumbers), new Cell(net, style, 1.8f, Side.End, areNumbers));

        private void WriteTotals()
        {
            writer.Rule();
            writer.Pair(Word("Net"), Amount(receipt.Net), _usual);
            foreach (var rate in receipt.Lines.GroupBy(l => l.TaxRatePercent)) writer.Pair($"{Word("Tax")} {Count(rate.Key)}%", Amount(rate.Sum(l => l.Tax)), _usual);
            writer.Pair(Word("Total"), $"Rs {(receipt.Total % 1 == 0 ? receipt.Total.ToString("#,##0", Numbers) : Amount(receipt.Total))}", _large);
            foreach (var payment in receipt.Payments) writer.Pair(Word($"{nameof(PaymentMethod)}.{payment.Method}"), Amount(payment.Amount), _usual);
            writer.Rule();
        }

        private void WriteTax()
        {
            if (receipt.TaxResult.TaxNumber is { } number)
            {
                writer.Centre(Word("TaxNumber"), _usual);
                writer.Centre(number, _strong);
            }

            writer.Centre(Word($"TaxStatus.{receipt.TaxResult.Status}"), _usual);
            writer.Space(paper.TextSize);
        }

        private string Word(string engineName) =>
            receipt.Labels.GetValueOrDefault(engineName) ?? moreWords.GetValueOrDefault(engineName) ?? engineName;

        private string Time(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, zone).ToString("dd-MM-yyyy HH:mm", Numbers);
    }
}
