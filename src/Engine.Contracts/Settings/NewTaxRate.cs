namespace Engine.Contracts.Settings;

/// <summary>A rate as an owner enters it.</summary>
/// <param name="Category">A category that already has a rate.</param>
/// <param name="PaymentKind">"Cash" or "Digital", or null if it does not depend on how the bill is paid. As in the rate that it follows.</param>
/// <param name="Percent">For example 16 for 16%.</param>
public sealed record NewTaxRate(string Category, string? PaymentKind, decimal Percent);
