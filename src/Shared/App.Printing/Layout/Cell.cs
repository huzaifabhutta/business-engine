using App.Printing.Text;

namespace App.Printing.Layout;

/// <summary>Where text stands in its space. Start is the side where reading begins.</summary>
internal enum Side
{
    Start,
    Centre,
    End,
}

/// <summary>Text with a share of the width of a row.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Style">How it looks.</param>
/// <param name="Share">Its part of the width, or 0 for as much as it needs.</param>
/// <param name="Side">Where it stands.</param>
/// <param name="IsNumber">Amounts, numbers and times are read from left to right in every language.</param>
internal sealed record Cell(string Text, TextStyle Style, float Share, Side Side, bool IsNumber = false);
