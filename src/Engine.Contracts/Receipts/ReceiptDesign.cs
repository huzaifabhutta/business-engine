namespace Engine.Contracts.Receipts;

/// <summary>What a business adds to its receipts. The rest of them is the same for everybody.</summary>
/// <param name="Logo">A PNG file as Base64, or null. A copy of an old receipt has the logo of today.</param>
/// <param name="ClosingLine">The last line, or null. It is saved with each sale.</param>
public sealed record ReceiptDesign(string? Logo, string? ClosingLine);
