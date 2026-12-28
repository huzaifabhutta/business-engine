using Engine.Contracts.Commands;

namespace Engine.Contracts.Receipts;

/// <summary>Records one more copy and returns its content. Only the first copy is the original.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Medium">Paper or digital.</param>
public sealed record IssueReceipt(Guid DocumentId, ReceiptMedium Medium) : ICommand<Receipt>;
