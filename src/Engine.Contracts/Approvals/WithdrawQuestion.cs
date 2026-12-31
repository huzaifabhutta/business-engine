using Engine.Contracts.Commands;

namespace Engine.Contracts.Approvals;

/// <summary>Nobody needs the answer of an owner any more. Returns false if the question was over already.</summary>
/// <param name="QuestionId">The question.</param>
public sealed record WithdrawQuestion(Guid QuestionId) : ICommand<bool>;
