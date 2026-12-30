using App.Printing.Layout;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace App.Printing.Tests;

public sealed class ReceiptPictureTests
{
    public static TheoryData<string, string> SizesAndLanguages { get; } = new(from p in PaperSize.All from l in new[] { "en", "ur" } select (p.Name, l));

    [Theory]
    [MemberData(nameof(SizesAndLanguages))]
    public void Every_line_amount_and_word_is_on_the_paper(string paper, string language)
    {
        var receipt = SampleReceipts.Sale(language);
        var (_, texts) = Draw(receipt, paper);
        var all = string.Join(' ', texts.Select(t => t.Text));
        string[] words = [.. new[] { "InvoiceNumber", "CompletedAt", "Operator", "Net", "Tax", "Total", "PaymentMethod.Cash", "PaymentMethod.Raast", "TaxNumber", "TaxStatus.Issued" }
            .Select(name => receipt.Labels[name])];
        string[] facts =
        [
            receipt.Header.BusinessName, receipt.Header.SiteName, receipt.Header.TaxRegistration!, receipt.Header.OperatorName, "LHR-1-000123", "29-12-2026 20:05",
            "2,200.00", "240.00", "1,625.00", "4,065.00", "16%", "390.40", "5%", "81.25", "Rs 4,536.65", "4,000.00", "536.65", "7000071234567891",
            SampleReceipts.WordsOf(receipt)["Table"], "12", "2.5",
        ];
        Assert.All([.. words, .. facts], text => Assert.Contains(text, all, StringComparison.Ordinal));
        Assert.Contains(texts, t => t.Text == (paper == "A4" ? "200.00" : $"{receipt.Labels["Discount"]} 200.00"));
        foreach (var word in receipt.Lines.SelectMany(l => $"{l.Name} {l.SecondName}".Trim().Split(' ')).Concat(receipt.Header.Address.Split(' '))) Assert.Contains(word, all, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(SizesAndLanguages))]
    public void Nothing_leaves_the_paper_or_covers_something_else(string paper, string language)
    {
        var usual = SampleReceipts.MarkedReturn(language);
        var extreme = usual with
        {
            Header = usual.Header with { BusinessName = string.Concat(Enumerable.Repeat(language == "ur" ? "دسترخوان" : "Dastarkhwan", 9)) },
            InvoiceNumber = "LHR-GULBERG-12-7KQM2-999999999",
            Lines =
            [
                .. Enumerable.Range(1, 60).Select(i => usual.Lines[i % 3] with { Quantity = 9_999.999m, UnitPrice = 9_999_999.99m, Discount = 1_234_567.89m, Total = 99_999_999.99m }),
            ],
            Total = 9_999_999_999.99m,
            Notes = [new ReceiptNote("Table", string.Join(' ', Enumerable.Repeat(language == "ur" ? "صحن" : "Terrace", 20)))],
        };
        foreach (var receipt in new[] { usual, extreme })
        {
            var (pages, texts) = Draw(receipt, paper);
            var size = PaperSize.All.Single(p => p.Name == paper);
            Assert.All(texts, t => Assert.True(t.Left >= size.Margin - 1 && t.Right <= size.Width - size.Margin + 1 && t.Bottom <= pages[t.Page].Height, $"{t} leaves the paper"));
            foreach (var (one, other) in from a in texts from b in texts where !ReferenceEquals(a, b) && a.Page == b.Page select (a, b))
                Assert.False(one.Left < other.Right && other.Left < one.Right && one.Top < other.Bottom - 0.5f && other.Top < one.Bottom - 0.5f, $"{one} covers {other}");
            Assert.All(pages, p => Assert.False(HasInkAtTheSides(p, size.Margin), "Letters reach into the margin."));
            Assert.All(texts, t => Assert.True(HasInk(pages[t.Page], t), $"{t} cannot be seen"));
        }
    }

    [Theory]
    [MemberData(nameof(SizesAndLanguages))]
    public void Every_mark_can_be_seen(string paper, string language)
    {
        var receipt = SampleReceipts.MarkedReturn(language);
        var texts = Draw(receipt, paper).Texts.Select(t => t.Text).ToList();
        Assert.Contains(receipt.Labels["TestMode"], texts);
        Assert.Contains(receipt.Labels["CreditNote"], texts);
        Assert.Contains($"{receipt.Labels["Duplicate"]} 3", texts);
        Assert.Contains("30-12-2026 11:30", texts);
        var original = Draw(SampleReceipts.Sale(language), paper).Texts.Select(t => t.Text).ToList();
        foreach (var mark in new[] { "TestMode", "CreditNote", "Duplicate" }) Assert.DoesNotContain(original, t => t.Contains(receipt.Labels[mark], StringComparison.Ordinal));
        foreach (var status in Enum.GetValues<TaxStatus>())
        {
            var said = string.Join(' ', Draw(receipt with { TaxResult = new TaxResult(status, null, null, null) }, paper).Texts.Select(t => t.Text));
            Assert.Contains(receipt.Labels[$"TaxStatus.{status}"], said, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(SizesAndLanguages))]
    public void An_invoice_before_the_money_says_what_is_to_be_paid_and_not_that_it_was(string paper, string language)
    {
        var receipt = SampleReceipts.Sale(language) with { Due = 536.65m, Payments = [new(PaymentMethod.Card, 4_536.65m, null)] };
        var texts = Draw(receipt, paper).Texts.Select(t => t.Text).ToList();
        Assert.Contains($"{receipt.Labels["Due"]} · {receipt.Labels["PaymentMethod.Card"]}", texts);
        Assert.Contains("536.65", texts);
        Assert.DoesNotContain("4,536.65", texts);
    }

    [Theory]
    [MemberData(nameof(SizesAndLanguages))]
    public void Reading_begins_with_the_name_and_ends_with_the_amount(string paper, string language)
    {
        var receipt = SampleReceipts.Sale(language);
        var texts = Draw(receipt, paper).Texts;
        foreach (var (name, amount) in new[] { (receipt.Lines[1].Name, "240.00"), (receipt.Labels["Total"], "Rs 4,536.65"), (receipt.Labels["Net"], "4,065.00") })
        {
            var (first, last) = (texts.Last(t => t.Text == name), texts.Last(t => t.Text == amount));
            Assert.True(language == "ur" ? last.Right < first.Left : first.Right < last.Left, $"{first} and {last} are the wrong way round");
        }
    }

    [Fact]
    public void An_english_name_on_an_urdu_receipt_keeps_its_own_direction()
    {
        var sale = SampleReceipts.Sale("ur");
        var texts = Draw(sale with { Lines = [sale.Lines[0], sale.Lines[1] with { Name = "Naan (large)" }] }, "80mm").Texts;
        Assert.False(texts.Single(t => t.Text == "Naan (large)").IsRightToLeft);
        Assert.True(texts.Single(t => t.Text == sale.Lines[0].Name).IsRightToLeft);
    }

    [Fact]
    public void A_long_receipt_fills_several_sheets_and_keeps_every_line()
    {
        var sale = SampleReceipts.Sale("en");
        var receipt = sale with { Lines = [.. Enumerable.Range(1, 120).Select(i => sale.Lines[1] with { Name = $"Dish-{i}" })] };
        var (pages, texts) = Draw(receipt, "A4");
        Assert.InRange(pages.Count, 2, 5);
        Assert.All(pages, p => Assert.Equal((PaperSize.A4.Width, PaperSize.A4.PageHeight!.Value), (p.Width, p.Height)));
        Assert.Equal(Enumerable.Range(1, 120).Select(i => $"Dish-{i}"), texts.Where(t => t.Text.StartsWith("Dish-", StringComparison.Ordinal)).Select(t => t.Text));
        Assert.Single(Draw(receipt, "80mm").Pages);
    }

    [Fact]
    public void Words_that_an_old_receipt_does_not_know_are_not_left_out()
    {
        var sale = SampleReceipts.Sale("en");
        var texts = Draw(sale with { Labels = new Dictionary<string, string>(), Notes = [new ReceiptNote("Exchange", "Within 7 days")] }, "80mm").Texts.Select(t => t.Text).ToList();
        Assert.Contains("Total", texts);
        Assert.Contains("Exchange", texts);
    }

    [Fact]
    public void Several_receipts_can_be_drawn_at_the_same_time()
    {
        var expected = Draw(SampleReceipts.Sale("ur"), "80mm").Pages[0].ToPng();
        Parallel.For(0, 24, _ => Assert.Equal(expected, Draw(SampleReceipts.Sale("ur"), "80mm").Pages[0].ToPng()));
    }

    private static (IReadOnlyList<DotImage> Pages, IReadOnlyList<PlacedText> Texts) Draw(Receipt receipt, string paper)
    {
        var pages = ReceiptPicture.Draw(receipt, SampleReceipts.LookOf(receipt, PaperSize.All.Single(p => p.Name == paper)), out var texts);
        return (pages, texts);
    }

    private static bool HasInkAtTheSides(DotImage page, int margin) =>
        Enumerable.Range(0, page.Height).Any(y => Enumerable.Range(0, margin).Any(x => page.IsBlack(x, y) || page.IsBlack(page.Width - 1 - x, y)));

    /// <summary>Black on white, or white on black.</summary>
    private static bool HasInk(DotImage page, PlacedText text)
    {
        var dots = from y in Enumerable.Range((int)text.Top, (int)(text.Bottom - text.Top)) from x in Enumerable.Range((int)text.Left, (int)(text.Right - text.Left)) select page.IsBlack(x, y);
        return dots.Distinct().Count() == 2;
    }
}
