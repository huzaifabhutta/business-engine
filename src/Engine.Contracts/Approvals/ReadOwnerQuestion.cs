using Engine.Contracts.Queries;

namespace Engine.Contracts.Approvals;

/// <summary>What became of a question to the owners.</summary>
/// <param name="QuestionId">The question.</param>
public sealed record ReadOwnerQuestion(Guid QuestionId) : IQuery<OwnerQuestion>;
