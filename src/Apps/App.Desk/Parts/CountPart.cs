using System.Globalization;

namespace App.Desk.Parts;

/// <summary>A whole number of at least one, to type or to change with the arrows.</summary>
/// <param name="label">What it is called.</param>
/// <param name="value">What it holds at first.</param>
public sealed class CountPart(string label, decimal value = 1) : TextPart(label, value.ToString("0.###", CultureInfo.InvariantCulture))
{
    private const int Most = 999;

    /// <summary>The number, or null if it is none.</summary>
    internal decimal? Value => decimal.TryParse(Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) && IsRight(number) ? number : null;

    internal override DeskStep? Press(DeskKey key) => key switch
    {
        DeskKey.Up or DeskKey.Plus => DeskStep.Now(this, () => Step(1)),
        DeskKey.Down or DeskKey.Minus => DeskStep.Now(this, () => Step(-1)),
        _ => null,
    };

    /// <summary>What was sold in parts, such as half a kilogram, stays as it is. Nobody types such a number here.</summary>
    private bool IsRight(decimal number) => number == value || (number is >= 1 and <= Most && decimal.Truncate(number) == number);

    private void Step(int by)
    {
        Text = Math.Clamp((Value ?? 0) + by, 1, Most).ToString("0.###", CultureInfo.InvariantCulture);
        Mark();
    }
}
