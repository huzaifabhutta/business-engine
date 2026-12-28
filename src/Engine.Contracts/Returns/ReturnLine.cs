namespace Engine.Contracts.Returns;

/// <summary>What comes back from one line of a sale.</summary>
/// <param name="SaleLineId">The line of the original sale.</param>
/// <param name="Quantity">How much comes back.</param>
/// <param name="IsBackInStock">False when it cannot be sold again.</param>
public sealed record ReturnLine(Guid SaleLineId, decimal Quantity, bool IsBackInStock);
