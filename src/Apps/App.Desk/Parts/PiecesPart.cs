using System.Globalization;

namespace App.Desk.Parts;

/// <summary>How many there are of one banknote or coin, to type or to change with the plus and minus keys. Empty is none.</summary>
/// <param name="label">What it is called.</param>
/// <param name="worth">What one of them is worth.</param>
/// <param name="text">What it holds at first.</param>
public sealed class PiecesPart(string label, decimal worth, string text) : TextPart(label, text)
{
    private const int Most = 99_999;

    /// <summary>What one of them is worth.</summary>
    public decimal Worth => worth;

    /// <summary>What all of them are worth, or null if the text is no number.</summary>
    public decimal? Sum => Count * worth;

    /// <summary>How many, or null if the text is no number.</summary>
    internal int? Count => Trimmed.Length == 0 ? 0 : int.TryParse(Trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count <= Most ? count : null;

    internal override DeskStep? Press(DeskKey key) => key switch
    {
        DeskKey.Plus => DeskStep.Now(this, () => Step(1)),
        DeskKey.Minus => DeskStep.Now(this, () => Step(-1)),
        _ => base.Press(key),
    };

    private void Step(int by) => Text = Math.Clamp((Count ?? 0) + by, 0, Most) is > 0 and var count ? count.ToString(CultureInfo.InvariantCulture) : string.Empty;
}
