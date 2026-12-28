using Engine.Contracts.Queries;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Returns;

/// <summary>What would be paid back. The same calculation makes the credit note later.</summary>
/// <param name="SaleId">The original sale.</param>
/// <param name="Lines">What would come back.</param>
public sealed record PriceReturn(Guid SaleId, IReadOnlyList<ReturnLine> Lines) : IQuery<SaleTotal>;
