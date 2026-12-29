using App.Printing.Text;

namespace App.Printing.Tests.Text;

public sealed class ReadingOrderTests
{
    [Theory]
    [InlineData("Karahi 1/2 kg", false, "Karahi 1/2 kg")]
    [InlineData("Karahi 1/2 kg", true, "Karahi 1/2 kg")]
    [InlineData("LHR-1-000001", true, "LHR-1-000001")]
    [InlineData("29-12-2026 14:05", false, "29-12-2026 14:05")]
    [InlineData("Rs 1,234.50", true, "Rs 1,234.50")]
    [InlineData("نان", false, "<نان>")]
    [InlineData("ٹیکس 16%", true, "16%|< >|<ٹیکس>")]
    [InlineData("قیمت 1,234.50", true, "1,234.50|< >|<قیمت>")]
    [InlineData("نان 2 پلیٹ", true, "<پلیٹ>|< >|2|< >|<نان>")]
    [InlineData("نان 2 پلیٹ", false, "<پلیٹ>|< >|2|< >|<نان>")]
    [InlineData("چکن Karahi نان", true, "<نان>|< >|Karahi|< >|<چکن>")]
    [InlineData("Naan نان large", false, "Naan |<نان>| large")]
    [InlineData("رسید (نقل)", true, "<)>|<نقل>|< (>|<رسید>")]
    [InlineData("", true, "")]
    public void Mixed_text_is_put_in_the_order_the_eye_sees(string line, bool isRightToLeft, string expected) =>
        Assert.Equal(expected, string.Join('|', ReadingOrder.Arrange(line, isRightToLeft).Select(r => r.IsRightToLeft ? $"<{r.Text}>" : r.Text)));

    [Theory]
    [InlineData("چکن کڑاہی (فل)", false, true)]
    [InlineData("Karahi (نان)", true, false)]
    [InlineData("2 نان", false, true)]
    [InlineData("12 - 3", true, true)]
    [InlineData("12 - 3", false, false)]
    public void A_text_is_read_in_the_direction_of_its_first_letter(string text, bool isPaperRightToLeft, bool expected) =>
        Assert.Equal(expected, ReadingOrder.IsRightToLeft(text, isPaperRightToLeft));

    [Fact]
    public void Marks_stay_with_their_letter_and_hidden_signs_are_left_out()
    {
        var run = Assert.Single(ReadingOrder.Arrange("\u2066قِیمہ\u2069\u0007", false));
        Assert.Equal(new TextRun("قِیمہ", true, true), run);
        Assert.Equal(new TextRun("می\u200Cروم", true, true), Assert.Single(ReadingOrder.Arrange("می\u200Cروم", true)));
    }

    [Fact]
    public void No_letter_is_lost_or_repeated_whatever_is_written()
    {
        const string Letters = "ab Z09.,:-+/%() نانقیمہ۲۔،\u0650é";
        RandomCases.Run(500, random =>
        {
            var line = string.Concat(Enumerable.Range(0, random.Next(0, 24)).Select(_ => Letters[random.Next(Letters.Length)]));
            foreach (var isRightToLeft in new[] { true, false })
                Assert.Equal(line.Order(), string.Concat(ReadingOrder.Arrange(line, isRightToLeft).Select(r => r.Text)).Order());
        });
    }
}
