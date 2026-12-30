namespace App.Printing.Text;

/// <summary>Letters that are read in one direction and drawn with one font.</summary>
/// <param name="Text">The letters, in the order in which they are written.</param>
/// <param name="IsRightToLeft">Whether they are read from right to left.</param>
/// <param name="IsUrdu">Whether they need the Urdu font.</param>
internal readonly record struct TextRun(string Text, bool IsRightToLeft, bool IsUrdu);
