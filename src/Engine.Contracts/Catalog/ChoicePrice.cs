namespace Engine.Contracts.Catalog;

/// <summary>What a customer would pay for their choices, before anything is ordered.</summary>
/// <param name="Cash">The total if it is paid in cash.</param>
/// <param name="CashTax">The tax in it.</param>
/// <param name="Digital">The total if it is paid by card, Raast or wallet.</param>
/// <param name="DigitalTax">The tax in it.</param>
public sealed record ChoicePrice(decimal Cash, decimal CashTax, decimal Digital, decimal DigitalTax);
