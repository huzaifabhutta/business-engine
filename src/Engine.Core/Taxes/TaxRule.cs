namespace Engine.Core.Taxes;

/// <summary>A tax rate that applies from a date until a newer rule replaces it.</summary>
/// <param name="AuthorityCode">The authority that set it.</param>
/// <param name="Category">The kind of goods or service it is for.</param>
/// <param name="PaymentKind">Null if the rate does not depend on how the bill is paid.</param>
/// <param name="Rate">The rate.</param>
/// <param name="StartsOn">The first day it applies.</param>
/// <param name="Confirmation">Null as long as nobody confirmed the rate.</param>
public sealed record TaxRule(
    string AuthorityCode, string Category, PaymentKind? PaymentKind, TaxRate Rate, DateOnly StartsOn, TaxConfirmation? Confirmation);
