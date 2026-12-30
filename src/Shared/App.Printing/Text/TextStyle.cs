namespace App.Printing.Text;

/// <summary>How text looks.</summary>
/// <param name="Size">The height of the letters in dots.</param>
/// <param name="IsBold">Whether it is bold.</param>
internal readonly record struct TextStyle(float Size, bool IsBold = false);
