using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>An owner answers what the staff of a site asked. The site checks everything again before it counts there.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="IsApproved">Whether the customer gets the discount.</param>
public sealed record AnswerOwnerQuestion(Guid QuestionId, bool IsApproved) : ICommand<bool>;
