using System.Reflection;
using Engine.Contracts.Receipts;
using Engine.Contracts.Tax;
using Engine.Runtime.Labels;
using Engine.Runtime.Receipts;
using static Engine.Runtime.Tests.Example;

namespace Engine.Runtime.Tests.Receipts;

public sealed class ReceiptBuilderTests
{
    private static readonly string[] PrintingWords = ["Paper", "Width", "Font", "Printer", "Bold", "Image"];
    private static readonly TaxResult Pending = new(TaxStatus.Pending, null, null, null);
    private static readonly ReceiptCopy Original = new(1, DateTimeOffset.UnixEpoch, "Operator");

    [Fact]
    public void A_receipt_shows_the_sale_as_it_was_saved()
    {
        var sale = Document([Line(discount: 10)], [Paid(232)]);
        var receipt = ReceiptBuilder.Build(sale, Pending, [], Original);

        Assert.Equal((200m, 32m, 232m, 10m), (receipt.Net, receipt.Tax, receipt.Total, receipt.Discount));
        Assert.Equal((sale.InvoiceNumber, sale.CompletedAt, sale.Header), (receipt.InvoiceNumber, receipt.CompletedAt, receipt.Header));
        Assert.Equal(new ReceiptLine("چائے", 2, 100, 10, 16, 32, 232), Assert.Single(receipt.Lines));
        Assert.Equal(232m, Assert.Single(receipt.Payments).Amount);
    }

    [Fact]
    public void A_receipt_cannot_reach_todays_names_and_prices()
    {
        // Everything the builder can see is passed in, and none of it is a name or a price of today.
        var inputs = typeof(ReceiptBuilder).GetMethod(nameof(ReceiptBuilder.Build))!.GetParameters();
        Assert.Equal(["document", "taxResult", "notes", "copy", "due", "received"], inputs.Select(p => p.Name));

        var changeable = inputs[0].ParameterType.GetProperties().Where(p => p.SetMethod is { } set
            && !set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)));
        Assert.Empty(changeable);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ur")]
    public void Each_tax_status_has_its_own_words(string language)
    {
        var sale = Sale() with { Language = language, Labels = new LabelBook(ReceiptLabels.Standard).ForReceipt(language) };
        var words = Enum.GetValues<TaxStatus>()
            .Select(s => ReceiptBuilder.Build(sale, new TaxResult(s, null, null, null), [], Original))
            .Select(r => r.Labels[ReceiptLabels.Of(r.TaxResult.Status)]).ToArray();

        Assert.Equal(5, words.Distinct().Count());
    }

    [Fact]
    public void Notes_are_added_without_changing_any_amount()
    {
        var sale = Sale();
        var plain = ReceiptBuilder.Build(sale, Pending, [], Original);
        var noted = ReceiptBuilder.Build(sale, Pending, [new ReceiptNote("Total", "1")], Original);

        Assert.Equal("1", Assert.Single(noted.Notes).Value);
        Assert.Equal((plain.Net, plain.Tax, plain.Total), (noted.Net, noted.Tax, noted.Total));
        Assert.Equal(plain.Lines, noted.Lines);
    }

    [Fact]
    public void Later_copies_and_test_receipts_are_marked()
    {
        var sale = Sale() with { IsTestMode = true };
        Assert.False(ReceiptBuilder.Build(sale, Pending, [], Original).IsDuplicate);
        Assert.True(ReceiptBuilder.Build(sale, Pending, [], Original with { Number = 2 }).IsDuplicate);
        Assert.True(ReceiptBuilder.Build(sale, Pending, [], Original).IsTestMode);
    }

    [Fact]
    public void Receipt_content_has_no_paper_size_font_or_printer_command()
    {
        var names = new[] { typeof(Receipt), typeof(ReceiptHeader), typeof(ReceiptLine), typeof(ReceiptNote) }
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)).Select(p => p.Name);
        Assert.DoesNotContain(names, n => PrintingWords.Any(w => n.Contains(w, StringComparison.Ordinal)));
    }
}
