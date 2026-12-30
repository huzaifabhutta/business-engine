using Engine.Contracts.Commands;

namespace Engine.Contracts.Sales;

/// <summary>
/// Allows a discount above the limit before anyone pays, so that the operator can go on alone. Whoever sends it answers for it, and
/// both names stand among the exceptions once the sale is completed. Returns the amount.
/// </summary>
/// <param name="SubjectId">The order, or the sale if there is no order.</param>
/// <param name="Amount">The most that the customer need not pay, in rupees.</param>
/// <param name="Reason">Why.</param>
public sealed record ApproveDiscount(Guid SubjectId, decimal Amount, string Reason) : ICommand<decimal>;
