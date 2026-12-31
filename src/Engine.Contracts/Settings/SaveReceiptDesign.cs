using Engine.Contracts.Commands;

namespace Engine.Contracts.Settings;

/// <summary>Changes the logo and the closing line of new receipts. Returns the version of the settings.</summary>
/// <param name="Logo">A PNG file as Base64, or null for none. At most 30,000 bytes.</param>
/// <param name="ClosingLine">For example "Thank you for your visit.", or null for none.</param>
public sealed record SaveReceiptDesign(string? Logo, string? ClosingLine) : ICommand<int>;
