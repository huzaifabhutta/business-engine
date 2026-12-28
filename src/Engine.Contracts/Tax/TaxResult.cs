namespace Engine.Contracts.Tax;

/// <summary>The authority's answer.</summary>
/// <param name="Status">Where the document stands.</param>
/// <param name="TaxNumber">The number to print.</param>
/// <param name="QrContent">What the printed QR code must hold.</param>
/// <param name="Message">The authority's message, for the manager.</param>
public sealed record TaxResult(TaxStatus Status, string? TaxNumber, string? QrContent, string? Message);
