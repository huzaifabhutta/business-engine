namespace App.Printing.Layout;

/// <summary>Where a text is on the paper. Used to check that nothing is lost or covered.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Page">The page, from 0.</param>
/// <param name="Left">The first dot.</param>
/// <param name="Top">The first row.</param>
/// <param name="Right">The first dot after it.</param>
/// <param name="Bottom">The first row after it.</param>
/// <param name="IsRightToLeft">Whether it is read from right to left.</param>
internal sealed record PlacedText(string Text, int Page, float Left, float Top, float Right, float Bottom, bool IsRightToLeft);
