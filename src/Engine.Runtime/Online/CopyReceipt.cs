using Engine.Contracts.Commands;
using Engine.Contracts.Receipts;

namespace Engine.Runtime.Online;

/// <summary>Takes a copy of a receipt from the cloud. It is always marked as a duplicate, because the site gave out the original.</summary>
/// <param name="DocumentId">The completed sale or return.</param>
public sealed record CopyReceipt(Guid DocumentId) : ICommand<Receipt>;
