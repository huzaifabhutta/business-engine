namespace Engine.Contracts.Tax;

/// <summary>A device that takes payments, and its number at the tax authority.</summary>
/// <param name="Code">Its part of the invoice number.</param>
/// <param name="Name">So that people recognise it.</param>
/// <param name="Registration">The number from the authority, or null if none was entered.</param>
public sealed record TaxStation(string Code, string Name, string? Registration);
