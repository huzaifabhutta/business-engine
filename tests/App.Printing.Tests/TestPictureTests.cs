
namespace App.Printing.Tests;

public sealed class TestPictureTests
{
    [Theory]
    [InlineData("58mm")]
    [InlineData("80mm")]
    public void A_test_page_names_its_printer_and_reaches_both_edges_of_the_paper(string size)
    {
        var paper = PaperSize.All.Single(p => p.Name == size);
        var page = Assert.Single(TestPicture.Draw("Kitchen باورچی خانہ", paper, new DateTimeOffset(2026, 12, 29, 21, 5, 0, TimeSpan.FromHours(5)), out var texts));

        var all = string.Join('\n', texts.Select(t => t.Text));
        foreach (var text in new[] { "TEST", "ٹیسٹ", "Kitchen", size, "29-12-2026 21:05", "successful", "کامیاب" }) Assert.Contains(text, all, StringComparison.Ordinal);
        Assert.Equal(paper.Width, page.Width);

        // A line from one edge to the other shows whether the paper size is the right one.
        Assert.Contains(Enumerable.Range(0, page.Height), y => Enumerable.Range(paper.Margin, paper.Width - (2 * paper.Margin)).All(x => page.IsBlack(x, y)));
    }
}
