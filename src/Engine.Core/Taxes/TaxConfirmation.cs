namespace Engine.Core.Taxes;

/// <summary>Who checked that a rate is right, and when.</summary>
/// <param name="By">The person who confirmed it.</param>
/// <param name="On">The day they did.</param>
public sealed record TaxConfirmation(string By, DateOnly On);
