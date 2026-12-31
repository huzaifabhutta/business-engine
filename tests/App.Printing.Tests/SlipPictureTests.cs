using App.Printing.Layout;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;

namespace App.Printing.Tests;

public sealed class SlipPictureTests
{
    [Theory]
    [MemberData(nameof(ReceiptPictureTests.SizesAndLanguages), MemberType = typeof(ReceiptPictureTests))]
    public void A_slip_says_who_paid_how_much_and_what_is_left(string paper, string language)
    {
        var slip = Slip(language);
        var texts = Draw(slip, paper);
        var all = string.Join(' ', texts.Select(t => t.Text));
        string[] expected =
        [
            slip.Header.BusinessName, slip.Labels["AccountPayment"], slip.Labels["Customer"], "Bilal", slip.Labels["PaymentMethod.Cheque"], "Rs 1,500", "CHQ-7781", slip.Labels["Balance"], "Rs 588.50", "29-12-2026 20:05",
        ];
        Assert.All(expected, text => Assert.Contains(text, all, StringComparison.Ordinal));
        Assert.DoesNotContain(slip.Labels["Duplicate"], all, StringComparison.Ordinal);
        Assert.DoesNotContain(slip.Labels["InvoiceNumber"], all, StringComparison.Ordinal);
        Assert.Contains($"{slip.Labels["Duplicate"]} 2", Draw(slip with { CopyNumber = 2 }, paper).Select(t => t.Text));
    }

    [Theory]
    [MemberData(nameof(ReceiptPictureTests.SizesAndLanguages), MemberType = typeof(ReceiptPictureTests))]
    public void Long_names_and_large_amounts_stay_on_the_paper(string paper, string language)
    {
        var size = PaperSize.All.Single(p => p.Name == paper);
        var slip = Slip(language) with { CustomerName = string.Concat(Enumerable.Repeat("Bilal", 12)), Reference = new string('8', 60), Amount = 9_999_999_999.99m, Balance = -9_999_999_999.99m, CopyNumber = 12 };
        Assert.All(Draw(slip, paper), t => Assert.True(t.Left >= size.Margin - 1 && t.Right <= size.Width - size.Margin + 1, $"{t} leaves the paper"));
    }

    private static PaymentSlip Slip(string language)
    {
        var receipt = SampleReceipts.Sale(language);
        return new PaymentSlip(
            Guid.NewGuid(), receipt.Header, "Bilal", receipt.CompletedAt, PaymentMethod.Cheque, "CHQ-7781", 1_500, 588.5m, 1, receipt.CompletedAt, "Sana", false, language, receipt.Labels);
    }

    private static IReadOnlyList<PlacedText> Draw(PaymentSlip slip, string paper)
    {
        SlipPicture.Draw(slip, SampleReceipts.LookOf(SampleReceipts.Sale(slip.Language), PaperSize.All.Single(p => p.Name == paper)), out var texts);
        return texts;
    }
}
