using Engine.Contracts.Commands;

namespace Engine.Contracts.Approvals;

/// <summary>
/// Puts a discount above the limit to the owners of the site, who can answer over the internet. Meanwhile, a manager can still allow it here.
/// Asking the same again while it waits gives the question that is there already.
/// </summary>
/// <param name="QuestionId">The ID of the new question.</param>
/// <param name="SubjectId">The order, or the sale if there is no order.</param>
/// <param name="Amount">The most that the customer need not pay, in rupees.</param>
/// <param name="Reason">Why.</param>
/// <param name="Place">Where the customer is, as the staff call it, or null.</param>
public sealed record AskOwners(Guid QuestionId, Guid SubjectId, decimal Amount, string Reason, string? Place = null) : ICommand<OwnerQuestion>;
