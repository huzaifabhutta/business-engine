namespace Engine.Contracts.Sales;

/// <summary>The result of completing a sale.</summary>
/// <param name="SaleId">The sale's ID.</param>
/// <param name="InvoiceNumber">The number people and tax authorities use.</param>
/// <param name="Net">Before tax, in rupees.</param>
/// <param name="Tax">In rupees.</param>
/// <param name="Total">What the customer pays.</param>
public sealed record CompletedSale(Guid SaleId, string InvoiceNumber, decimal Net, decimal Tax, decimal Total);
