namespace App.Printing;

/// <summary>What a receipt needs besides its content. It belongs to the site and its printer.</summary>
/// <param name="Paper">What fits on the paper.</param>
/// <param name="Zone">The time zone of the site.</param>
/// <param name="MoreWords">Words for the notes of modules, by engine name. The words of the receipt itself come first.</param>
/// <param name="Logo">Shown at the top, or null.</param>
public sealed record ReceiptLook(PaperSize Paper, TimeZoneInfo Zone, IReadOnlyDictionary<string, string> MoreWords, Logo? Logo);
