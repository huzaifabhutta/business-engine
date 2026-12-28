using Engine.Contracts.Queries;

namespace Engine.Contracts.Sales;

/// <summary>
/// The sales and credit notes of one business day, the newest first. An earlier day needs the permission for old receipts.
/// </summary>
/// <param name="BusinessDate">The day, or null for the day that is open now.</param>
public sealed record ListSales(DateOnly? BusinessDate) : IQuery<IReadOnlyList<SaleInfo>>;
