using App.Printing.Text;
using SkiaSharp;

namespace App.Printing.Layout;

/// <summary>Writes rows from the top to the bottom and begins a new page when one is full.</summary>
/// <param name="paper">The paper.</param>
/// <param name="isRightToLeft">Whether reading begins at the right.</param>
internal sealed class PaperWriter(PaperSize paper, bool isRightToLeft) : IDisposable
{
    private readonly Typesetter _typesetter = new();
    private readonly List<(float Height, Action<SKCanvas, int, float> Draw)> _rows = [];

    /// <summary>What was written and where, after <see cref="Print"/>.</summary>
    public List<PlacedText> Texts { get; } = [];

    /// <summary>The width between the margins.</summary>
    public float Width => paper.Width - (2 * paper.Margin);

    private float Gap => paper.TextSize / 2f;

    /// <summary>Text in the middle.</summary>
    public void Centre(string text, TextStyle style) => Row(new Cell(text, style, 1, Side.Centre));

    /// <summary>A name at the start and its value at the end.</summary>
    public void Pair(string name, string value, TextStyle style, bool isNumber = true) =>
        Row(new Cell(name, style, 1, Side.Start), new Cell(value, style, 0, Side.End, isNumber));

    /// <summary>Texts beside each other. Each one takes as many lines as it needs.</summary>
    public void Row(params Cell[] cells) => Add(cells, isStamp: false);

    /// <summary>White on black, so that nobody can overlook it.</summary>
    public void Stamp(string text, TextStyle style) => Add([new Cell(text, style, 1, Side.Centre)], isStamp: true);

    /// <summary>A picture in the middle. Its dots are printed as they are.</summary>
    public void Picture(DotImage picture) => _rows.Add((picture.Height, (canvas, _, top) =>
    {
        using var paint = new SKPaint { Color = SKColors.Black };
        var (left, first) = (MathF.Round((paper.Width - picture.Width) / 2f), MathF.Round(top));
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                if (picture.IsBlack(x, y)) canvas.DrawRect(left + x, first + y, 1, 1, paint);
            }
        }
    }
    ));

    /// <summary>An empty space.</summary>
    public void Space(float height) => _rows.Add((height, (_, _, _) => { }));

    /// <summary>A line across the paper.</summary>
    public void Rule(float thickness = 2) => _rows.Add((Gap + thickness, (canvas, _, top) =>
    {
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(paper.Margin, MathF.Round(top + (Gap / 2)), Width, thickness, paint);
    }
    ));

    /// <summary>Draws everything that was written.</summary>
    /// <returns>The pages. A roll has one.</returns>
    public IReadOnlyList<DotImage> Print()
    {
        var most = paper.PageHeight - (2f * paper.Margin);
        var pages = new List<List<(float Height, Action<SKCanvas, int, float> Draw)>> { new() };
        foreach (var row in _rows)
        {
            if (pages[^1].Count > 0 && pages[^1].Sum(r => r.Height) + row.Height > most) pages.Add([]);
            pages[^1].Add(row);
        }

        return [.. pages.Select((rows, page) => Draw(rows, page))];
    }

    /// <inheritdoc/>
    public void Dispose() => _typesetter.Dispose();

    private DotImage Draw(List<(float Height, Action<SKCanvas, int, float> Draw)> rows, int page)
    {
        var top = paper.PageHeight is null ? 0f : paper.Margin;
        var height = paper.PageHeight ?? Math.Max(1, (int)MathF.Ceiling(rows.Sum(r => r.Height)));
        using var bitmap = new SKBitmap(paper.Width, height, SKColorType.Gray8, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            foreach (var row in rows)
            {
                row.Draw(canvas, page, top);
                top += row.Height;
            }
        }

        return DotImage.From(bitmap);
    }

    private void Add(IReadOnlyList<Cell> cells, bool isStamp)
    {
        var columns = Place(cells);
        var padding = isStamp ? Gap / 2 : 0;
        var height = columns.Max(c => c.Lines.Sum(l => l.Height));
        _rows.Add((height + (2 * padding), (canvas, page, top) =>
        {
            using var paint = new SKPaint { Color = isStamp ? SKColors.White : SKColors.Black, IsAntialias = true };
            if (isStamp)
            {
                using var back = new SKPaint { Color = SKColors.Black };
                canvas.DrawRect(paper.Margin, MathF.Round(top), Width, MathF.Round(height + (2 * padding)) - 2, back);
            }

            foreach (var (lines, left, width, side, isTurned) in columns)
            {
                var y = top + padding;
                foreach (var line in lines)
                {
                    var x = MathF.Round(side switch
                    {
                        Side.Centre => left + ((width - line.Width) / 2),
                        Side.Start => isRightToLeft ? left + width - line.Width : left,
                        _ => isRightToLeft ? left : left + width - line.Width,
                    });
                    line.Draw(canvas, x, MathF.Round(y), paint);
                    Texts.Add(new PlacedText(line.Text, page, x, y, x + line.Width, y + line.Height, isTurned));
                    y += line.Height;
                }
            }
        }
        ));
    }

    /// <summary>Cells that take what they need are measured first, but never get more than half of the row together.</summary>
    private List<(IReadOnlyList<SetLine> Lines, float Left, float Width, Side Side, bool IsRightToLeft)> Place(IReadOnlyList<Cell> cells)
    {
        var space = Width - (Gap * (cells.Count - 1));
        var fitting = cells.Count(c => c.Share == 0);
        var widths = cells.Select(c => c.Share > 0 ? 0 : Math.Min(space / 2 / fitting, _typesetter.Set(c.Text, c.Style, Reads(c)).Width + 1)).ToArray();
        var rest = (space - widths.Sum()) / cells.Sum(c => c.Share);
        var placed = new List<(IReadOnlyList<SetLine>, float, float, Side, bool)>();
        var start = 0f;
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var width = cell.Share > 0 ? cell.Share * rest : widths[i];
            var left = paper.Margin + (isRightToLeft ? Width - start - width : start);
            placed.Add((_typesetter.Break(cell.Text, cell.Style, width, Reads(cell)), left, width, cell.Side, Reads(cell)));
            start += width + Gap;
        }

        return placed;
    }

    private bool Reads(Cell cell) => !cell.IsNumber && ReadingOrder.IsRightToLeft(cell.Text, isRightToLeft);
}
