namespace Engine.Contracts.Settings;

/// <summary>A tax rate that applies from a day until a newer one replaces it.</summary>
/// <param name="Category">The kind of goods or service it is for.</param>
/// <param name="PaymentKind">"Cash" or "Digital", or null if it does not depend on how the bill is paid.</param>
/// <param name="Percent">For example 16 for 16%.</param>
/// <param name="StartsOn">The first business day it applies.</param>
/// <param name="ConfirmedBy">Who checked that it is right, or null as long as nobody did.</param>
public sealed record SiteTaxRate(string Category, string? PaymentKind, decimal Percent, DateOnly StartsOn, string? ConfirmedBy);
