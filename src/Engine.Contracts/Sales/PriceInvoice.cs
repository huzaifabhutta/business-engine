using Engine.Contracts.Queries;

namespace Engine.Contracts.Sales;

/// <summary>What an invoice that is not paid yet comes to, for each way of paying.</summary>
/// <param name="SaleId">The invoice.</param>
public sealed record PriceInvoice(Guid SaleId) : IQuery<SalePrice>;
