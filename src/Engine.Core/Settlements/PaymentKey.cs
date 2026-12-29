namespace Engine.Core.Settlements;

/// <summary>Names one payment. A sale can have several.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Position">Which payment of it.</param>
public readonly record struct PaymentKey(Guid DocumentId, int Position);
