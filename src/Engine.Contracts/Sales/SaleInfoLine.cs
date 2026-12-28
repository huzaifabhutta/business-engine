namespace Engine.Contracts.Sales;

/// <summary>One line of a finished sale or credit note.</summary>
/// <param name="LineId">The line's ID.</param>
/// <param name="Name">The name at the time of sale.</param>
/// <param name="Quantity">How many.</param>
/// <param name="Returned">How many of them came back until now.</param>
/// <param name="Total">With tax, after discounts.</param>
public sealed record SaleInfoLine(Guid LineId, string Name, decimal Quantity, decimal Returned, decimal Total);
