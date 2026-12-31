using Engine.Contracts.Queries;

namespace App.Site.Printing;

/// <summary>Draws an invented receipt exactly as a printer would get it, with a logo and a closing line that nobody saved yet. The answer is a PNG file as Base64.</summary>
/// <param name="Logo">A PNG file as Base64, or null for none.</param>
/// <param name="ClosingLine">The last line, or null for none.</param>
public sealed record DrawSampleReceipt(string? Logo, string? ClosingLine) : IQuery<string>;
