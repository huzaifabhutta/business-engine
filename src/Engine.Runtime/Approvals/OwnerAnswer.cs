using Engine.Contracts.Approvals;

namespace Engine.Runtime.Approvals;

/// <summary>What an owner said to a question, on its way to the site.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="State">Approved, declined, or that no owner can sign in there.</param>
/// <param name="UserId">The owner, or an empty ID if nobody is there.</param>
/// <param name="Name">Their name.</param>
public sealed record OwnerAnswer(Guid QuestionId, OwnerQuestionState State, Guid UserId, string Name);
