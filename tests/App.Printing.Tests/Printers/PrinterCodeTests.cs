using App.Printing.Printers;

namespace App.Printing.Tests.Printers;

public sealed class PrinterCodeTests
{
    [Fact]
    public void A_printer_gets_exactly_the_picture_in_parts_that_it_can_hold()
    {
        foreach (var paper in new[] { PaperSize.Narrow, PaperSize.Wide })
        {
            var receipt = SampleReceipts.MarkedReturn("ur");
            var image = ReceiptPicture.Draw(receipt, SampleReceipts.LookOf(receipt, paper))[0];
            var printed = Print([PrinterCode.Start, .. PrinterCode.Print(image).Select(p => new ReadOnlyMemory<byte>(p)), PrinterCode.Cut]);
            Assert.Equal(image.ToPng(), Assert.Single(printed.Pieces).ToPng());
            Assert.Equal((0, false, 0), (printed.DrawerPulses, printed.HasLooseEnd, printed.Unread));
            Assert.InRange(printed.LargestPart, 1, 9_216);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(129)]
    [InlineData(700)]
    public void Pictures_of_every_height_arrive_whole(int height)
    {
        var dots = new byte[height * 48];
        new Random(height).NextBytes(dots);
        var image = new DotImage(384, dots);
        Assert.Equal(image.ToPng(), Assert.Single(Print([.. PrinterCode.Print(image).Select(p => new ReadOnlyMemory<byte>(p)), PrinterCode.Cut]).Pieces).ToPng());
    }

    [Fact]
    public void The_drawer_opens_at_either_wire_without_moving_the_paper()
    {
        var printed = Print([PrinterCode.OpenDrawer]);
        Assert.Equal((2, 0, 0), (printed.DrawerPulses, printed.Pieces.Count, printed.Unread));
    }

    private static PrintedPaper Print(IEnumerable<ReadOnlyMemory<byte>> parts)
    {
        var paper = new PrintedPaper();
        foreach (var part in parts) paper.Feed(part.Span);
        return paper;
    }
}
