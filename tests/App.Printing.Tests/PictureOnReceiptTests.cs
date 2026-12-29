using App.Printing.Layout;
using Engine.Contracts.Receipts;
using Engine.Contracts.Tax;
using SkiaSharp;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace App.Printing.Tests;

public sealed class PictureOnReceiptTests
{
    [Fact]
    public void The_qr_code_says_exactly_what_the_tax_authority_sent()
    {
        string[] contents = ["7000071234567891", "https://e.example/v?no=LHR-1-000123&amt=4536.65&d=2026-12-29T20:05", "رسید 123", new string('x', 300), " spaces  stay "];
        foreach (var paper in PaperSize.All)
        {
            foreach (var content in contents)
                Assert.Equal(content, ReadQr(Print(With(content), paper)));
        }
    }

    [Fact]
    public void White_paper_surrounds_the_code_so_that_phones_find_it()
    {
        var code = QrPicture.Draw("7000071234567891", 200, 380)!;
        var black = (from y in Enumerable.Range(0, code.Height) from x in Enumerable.Range(0, code.Width) where code.IsBlack(x, y) select (x, y)).ToList();
        var square = code.Width / 29;
        Assert.Equal((4 * square, 4 * square), (black.Min(d => d.x), black.Min(d => d.y)));
        Assert.Equal((code.Width - (4 * square) - 1, code.Height - (4 * square) - 1), (black.Max(d => d.x), black.Max(d => d.y)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Without_content_there_is_no_code(string? content) => Assert.Null(ReadQr(Print(With(content), PaperSize.Wide)));

    [Fact]
    public void A_receipt_still_comes_out_when_its_code_is_too_large_for_the_paper()
    {
        var receipt = With(new string('x', 5_000));
        Assert.Equal(Print(With(null), PaperSize.Narrow).ToPng(), Print(receipt, PaperSize.Narrow).ToPng());
        Assert.Equal(Print(With(null), PaperSize.Narrow).ToPng(), Print(With(new string('x', 1_900)), PaperSize.Narrow).ToPng());
    }

    [Theory]
    [InlineData(3_000, 1_000)]
    [InlineData(500, 3_000)]
    [InlineData(40, 30)]
    public void A_logo_keeps_its_shape_and_never_becomes_wider_than_its_place(int width, int height)
    {
        var logo = Logo.TryRead(Picture(width, height, SKColors.Black))!;
        foreach (var paper in PaperSize.All)
        {
            var (without, with) = (Print(With(null), paper), Print(With(null), paper, logo));
            var top = paper.PageHeight is null ? 0 : paper.Margin;
            var end = top + LogoHeight(with, paper, top);
            var logoOnly = (from y in Enumerable.Range(top, end - top) from x in Enumerable.Range(0, paper.Width) where with.IsBlack(x, y) select (x, y)).ToList();
            var (wide, high) = (logoOnly.Max(d => d.x) - logoOnly.Min(d => d.x) + 1, logoOnly.Max(d => d.y) - logoOnly.Min(d => d.y) + 1);
            Assert.InRange(wide, 1, (int)Math.Min(width, paper.Width * 0.6));
            Assert.InRange(high, 1, Math.Min(height, paper.TextSize * 6));
            Assert.InRange((double)wide / high / ((double)width / height), 0.95, 1.05);
            Assert.InRange(logoOnly.Min(d => d.x) + (wide / 2), (paper.Width / 2) - 2, (paper.Width / 2) + 2);
            if (paper.PageHeight is null) Assert.True(with.Height > without.Height);
        }
    }

    [Fact]
    public void Grey_becomes_a_pattern_and_what_is_transparent_stays_white()
    {
        var grey = Logo.TryRead(Picture(200, 100, new SKColor(128, 128, 128)))!.Fit(200, 100);
        Assert.InRange(Darkness(grey), 0.45, 0.55);
        Assert.Equal(0, Darkness(Logo.TryRead(Picture(200, 100, SKColors.Transparent))!.Fit(200, 100)));
        Assert.Equal(1, Darkness(Logo.TryRead(Picture(200, 100, SKColors.Black))!.Fit(200, 100)));
    }

    [Fact]
    public void A_file_that_is_no_picture_is_refused()
    {
        var picture = Picture(100, 100, SKColors.Black);
        Assert.NotNull(Logo.TryRead(picture));
        Assert.Null(Logo.TryRead([]));
        Assert.Null(Logo.TryRead("%PDF-1.7 no picture"u8.ToArray()));
        Assert.Null(Logo.TryRead(Picture(4_001, 1, SKColors.Black)));
        Assert.Null(Logo.TryRead([.. picture, .. new byte[Logo.MaxBytes]]));
        Assert.Null(Logo.TryRead(picture[..30]));
    }

    private static Receipt With(string? content) => SampleReceipts.Sale("en") with { TaxResult = new TaxResult(TaxStatus.Issued, "7000071234567891", content, null) };

    private static DotImage Print(Receipt receipt, PaperSize paper, Logo? logo = null) => ReceiptPicture.Draw(receipt, SampleReceipts.LookOf(receipt, paper, logo))[0];

    /// <summary>The first rows, until one is empty.</summary>
    private static int LogoHeight(DotImage image, PaperSize paper, int top) =>
        Enumerable.Range(0, paper.TextSize * 7).First(y => !Enumerable.Range(0, paper.Width).Any(x => image.IsBlack(x, top + y)));

    private static double Darkness(DotImage image) =>
        (from y in Enumerable.Range(0, image.Height) from x in Enumerable.Range(0, image.Width) select image.IsBlack(x, y) ? 1 : 0).Average();

    private static byte[] Picture(int width, int height, SKColor colour)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(colour);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static string? ReadQr(DotImage image)
    {
        var grey = new byte[image.Width * image.Height];
        for (var i = 0; i < grey.Length; i++) grey[i] = image.IsBlack(i % image.Width, i / image.Width) ? byte.MinValue : byte.MaxValue;
        var source = new RGBLuminanceSource(grey, image.Width, image.Height, RGBLuminanceSource.BitmapFormat.Gray8);
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true, [DecodeHintType.CHARACTER_SET] = "UTF-8" };
        return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source)), hints)?.Text;
    }
}
