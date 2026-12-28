using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Runtime.Labels;

namespace Engine.Runtime.Tests.Labels;

public sealed class LabelBookTests
{
    private static readonly LabelBook Book = new(
        [.. ReceiptLabels.Standard, new Label("Item", "en", "Article"), new Label("Station", "en", "Till")]);

    [Fact]
    public void A_module_label_replaces_the_standard_one()
    {
        Assert.Equal("Article", Book.Find("Item", "en"));
        Assert.Equal("Article", Book.ForReceipt("en")["Item"]);
        Assert.Equal("آئٹم", Book.Find("Item", "ur"));
    }

    [Fact]
    public void A_missing_label_falls_back_to_english_and_then_to_the_engine_name()
    {
        Assert.Equal("Till", Book.Find("Station", "ur"));
        Assert.Equal("StockTag", Book.Find("StockTag", "ur"));
    }

    [Fact]
    public void Screens_get_every_known_word_in_the_language_of_the_site()
    {
        var words = Book.ForScreens("ur");
        Assert.Equal(("Till", "کل رقم"), (words["Station"], words["Total"]));
        Assert.Equal(ReceiptLabels.Names.Append("Station").Order(), words.Keys.Order());
    }

    [Fact]
    public void Urdu_labels_are_returned_unchanged() => Assert.Equal("کل رقم", Book.ForReceipt("ur")["Total"]);

    [Theory]
    [InlineData("en")]
    [InlineData("ur")]
    public void Every_receipt_word_has_a_label_in_each_language(string language)
    {
        var translated = ReceiptLabels.Standard.Where(l => l.Language == language).ToDictionary(l => l.EngineName, l => l.Text);

        Assert.Equal(ReceiptLabels.Names, translated.Keys);
        Assert.All(translated.Values, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.All(Enum.GetValues<PaymentMethod>(), m => Assert.Contains(ReceiptLabels.Of(m), translated.Keys));
        Assert.All(Enum.GetValues<TaxStatus>(), s => Assert.Contains(ReceiptLabels.Of(s), translated.Keys));
    }
}
