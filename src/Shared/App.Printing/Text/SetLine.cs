using SkiaSharp;

namespace App.Printing.Text;

/// <summary>A line of text that is ready to be drawn.</summary>
/// <param name="text">What it says.</param>
/// <param name="parts">Its joined letters, the leftmost first.</param>
internal sealed class SetLine(string text, IReadOnlyList<SetLine.Part> parts)
{
    /// <summary>Letters of one font.</summary>
    /// <param name="Letters">The joined letters, or null if there is nothing to see.</param>
    /// <param name="Width">How far they reach.</param>
    /// <param name="Above">How far they may reach above the line they stand on.</param>
    /// <param name="Below">How far they may reach below it.</param>
    public sealed record Part(SKTextBlob? Letters, float Width, float Above, float Below);

    public string Text => text;

    public float Width { get; } = parts.Sum(p => p.Width);

    public float Above { get; } = parts.Max(p => p.Above);

    public float Below { get; } = parts.Max(p => p.Below);

    public float Height => Above + Below;

    /// <summary>Draws it.</summary>
    /// <param name="canvas">Where.</param>
    /// <param name="left">Where it begins.</param>
    /// <param name="top">Its upper edge.</param>
    /// <param name="paint">Its colour.</param>
    public void Draw(SKCanvas canvas, float left, float top, SKPaint paint)
    {
        foreach (var part in parts)
        {
            if (part.Letters is not null) canvas.DrawText(part.Letters, left, top + Above, paint);
            left += part.Width;
        }
    }
}
