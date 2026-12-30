using System.Globalization;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace App.Printing.Text;

/// <summary>Joins letters and breaks text into lines. It is used for one picture and then thrown away.</summary>
internal sealed class Typesetter : IDisposable
{
    private static readonly Language Urdu = new("ur");
    private static readonly Language English = new("en");
    private readonly Dictionary<(bool IsUrdu, bool IsBold), SKShaper> _shapers = [];
    private readonly List<SKTextBlob> _letters = [];

    /// <summary>Breaks text so that no line is wider than the space. A word that is too long is cut.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="width">The space.</param>
    /// <param name="isRightToLeft">Whether the text as a whole is read from right to left.</param>
    /// <returns>The lines, at least one.</returns>
    public IReadOnlyList<SetLine> Break(string text, TextStyle style, float width, bool isRightToLeft)
    {
        var lines = new List<SetLine>();
        SetLine? line = null;
        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = Set(line is null ? word : $"{line.Text} {word}", style, isRightToLeft);
            if (longer.Width <= width)
            {
                line = longer;
                continue;
            }

            if (line is not null) lines.Add(line);
            var rest = word;
            while ((line = Set(rest, style, isRightToLeft)).Width > width)
            {
                var most = FindMost(rest, style, width, isRightToLeft);
                lines.Add(Set(rest[..most], style, isRightToLeft));
                rest = rest[most..];
                if (rest.Length > 0) continue;
                line = null;
                break;
            }
        }

        if (line is not null) lines.Add(line);
        return lines.Count > 0 ? lines : [Set(" ", style, isRightToLeft)];
    }

    /// <summary>Joins the letters of one line.</summary>
    /// <param name="line">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="isRightToLeft">Whether the line as a whole is read from right to left.</param>
    /// <returns>The line.</returns>
    public SetLine Set(string line, TextStyle style, bool isRightToLeft) =>
        new(line, [.. ReadingOrder.Arrange(line, isRightToLeft).DefaultIfEmpty(new TextRun(" ", false, false)).Select(r => Shape(r, style))]);

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var letters in _letters) letters.Dispose();
        foreach (var shaper in _shapers.Values) shaper.Dispose();
    }

    private SetLine.Part Shape(TextRun run, TextStyle style)
    {
        var typeface = Fonts.Find(run.IsUrdu, style.IsBold);
        if (!_shapers.TryGetValue((run.IsUrdu, style.IsBold), out var shaper))
            _shapers.Add((run.IsUrdu, style.IsBold), shaper = new SKShaper(typeface));
        using var font = new SKFont(typeface, style.Size) { Hinting = SKFontHinting.Full, Subpixel = false };
        using var buffer = new HarfBuzzSharp.Buffer();
        buffer.AddUtf16(run.Text);
        buffer.GuessSegmentProperties();
        buffer.Direction = run.IsRightToLeft ? Direction.RightToLeft : Direction.LeftToRight;
        buffer.Language = run.IsUrdu ? Urdu : English;
        var shaped = shaper.Shape(buffer, 0, 0, font);
        using var builder = new SKTextBlobBuilder();
        builder.AddPositionedRun(Array.ConvertAll(shaped.Codepoints, c => (ushort)c), font, shaped.Points);
        var letters = builder.Build();
        if (letters is not null) _letters.Add(letters);
        return new SetLine.Part(letters, shaped.Width, -font.Metrics.Ascent, font.Metrics.Descent);
    }

    /// <summary>How much of a long word fits. At least one letter, or it would never end.</summary>
    private int FindMost(string word, TextStyle style, float width, bool isRightToLeft)
    {
        var ends = StringInfo.ParseCombiningCharacters(word).Append(word.Length).Skip(1).ToArray();
        return ends.TakeWhile(end => Set(word[..end], style, isRightToLeft).Width <= width).DefaultIfEmpty(ends[0]).Last();
    }
}
