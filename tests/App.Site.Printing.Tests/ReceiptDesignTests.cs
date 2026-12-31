using App.Printing;
using App.Printing.Tests.Printers;
using App.Site.Tests;
using Engine.Contracts.Receipts;
using Engine.Contracts.Settings;
using SkiaSharp;

namespace App.Site.Printing.Tests;

public sealed class ReceiptDesignTests
{
    /// <summary>The logo and the name of the business, before anything that differs from one receipt to the next.</summary>
    private const int TopRows = 170;

    [Fact]
    public async Task The_printer_prints_the_logo_and_the_closing_line_exactly_as_the_preview_showed_them()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        var logo = DrawLogo();
        var preview = await PreviewAsync(node, logo, "آپ کی آمد کا شکریہ");
        Assert.Null((await node.Counter.AskAsync(new ReadReceiptDesign())).Logo);

        await node.Counter.SendAsync(new SaveReceiptDesign(logo, "آپ کی آمد کا شکریہ"));
        var receipt = await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "No receipt came out.");
        var paper = printer.Paper.Pieces[0];
        PrintingNode.AssertPicture(ReceiptPicture.Draw(receipt, new ReceiptLook(PaperSize.Wide, PrintingNode.Zone, new Dictionary<string, string>(), Logo.TryRead(logo))), paper);
        Assert.Equal(Rows(preview, 0, TopRows), Rows(paper, 0, TopRows));
        Assert.Equal("آپ کی آمد کا شکریہ", receipt.Labels["Closing"]);

        // Both really have something there.
        var plain = await PreviewAsync(node, null, null);
        Assert.NotEqual(Rows(plain, 0, TopRows), Rows(paper, 0, TopRows));
        Assert.True((await PreviewAsync(node, logo, null)).Height < preview.Height);
    }

    [Fact]
    public async Task A_preview_changes_nothing_and_refuses_what_could_not_be_printed()
    {
        await using var node = await PrintingNode.OpenAsync();
        byte[] broken = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        Assert.Equal("settings.logo-unreadable", (await node.Counter.RefusalAsync(new DrawSampleReceipt(Convert.ToBase64String(broken), null))).Code);
        Assert.Equal("settings.closing-line-invalid", (await node.Counter.RefusalAsync(new DrawSampleReceipt(null, new string('x', 121)))).Code);
        Assert.Equal(new ReceiptDesign(null, null), await node.Counter.AskAsync(new ReadReceiptDesign()));
    }

    [Fact]
    public async Task A_logo_that_nobody_can_read_does_not_keep_the_receipt_from_coming_out()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        byte[] broken = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        await node.Counter.SendAsync(new SaveReceiptDesign(Convert.ToBase64String(broken), null));
        var receipt = await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "No receipt came out.");
        PrintingNode.AssertReceipt(receipt, printer.Paper.Pieces[0]);
    }

    private static async Task<SKBitmap> PreviewAsync(TestNode node, string? logo, string? closingLine) =>
        SKBitmap.Decode(Convert.FromBase64String(await node.Counter.AskAsync(new DrawSampleReceipt(logo, closingLine))));

    private static string[] Rows(SKBitmap picture, int first, int count) => Read(picture.Width, first, count, (x, y) => picture.GetPixel(x, y).Red < 128);

    private static string[] Rows(DotImage picture, int first, int count) => Read(PaperSize.Wide.Width, first, count, picture.IsBlack);

    private static string[] Read(int width, int first, int count, Func<int, int, bool> isBlack) =>
        [.. Enumerable.Range(first, count).Select(y => string.Concat(Enumerable.Range(0, width).Select(x => isBlack(x, y) ? '#' : '.')))];

    /// <summary>A grey disc on black, so that shades become dots.</summary>
    private static string DrawLogo()
    {
        using var bitmap = new SKBitmap(240, 120);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = new SKColor(150, 150, 150) })
        {
            canvas.Clear(SKColors.Black);
            canvas.DrawCircle(120, 60, 50, paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return Convert.ToBase64String(data.ToArray());
    }
}
