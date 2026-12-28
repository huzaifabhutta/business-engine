using Engine.Contracts.Sales;

namespace Engine.Contracts.Returns;

/// <summary>Goods that a customer brings back.</summary>
/// <param name="ReturnId">The new credit note's ID.</param>
/// <param name="SaleId">The original sale.</param>
/// <param name="Lines">What comes back.</param>
/// <param name="Refunds">Must add up to the total of the return.</param>
/// <param name="Reason">Why it comes back.</param>
public sealed record ReturnDraft(
    Guid ReturnId, Guid SaleId, IReadOnlyList<ReturnLine> Lines, IReadOnlyList<Payment> Refunds, string Reason);
