namespace Engine.Runtime.Sales;

/// <summary>A discount above the limit that someone allowed.</summary>
/// <param name="SubjectId">The order, or the sale if there is no order.</param>
/// <param name="Amount">The most that the customer need not pay.</param>
/// <param name="Reason">Why.</param>
/// <param name="ApproverId">Who allowed it.</param>
/// <param name="ApproverName">Their name on that day.</param>
public sealed record DiscountApproval(Guid SubjectId, decimal Amount, string Reason, Guid ApproverId, string ApproverName);
