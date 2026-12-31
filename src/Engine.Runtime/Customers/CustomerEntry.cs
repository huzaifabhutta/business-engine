using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>A change of what a customer owes.</summary>
/// <param name="ContactId">The customer.</param>
/// <param name="Kind">Why it changed.</param>
/// <param name="Change">Above zero when they owe more.</param>
/// <param name="Method">How they paid, if they paid.</param>
/// <param name="Reference">The number of that payment, if there is one.</param>
/// <param name="DocumentId">The sale or credit note it belongs to.</param>
/// <param name="Stamp">Who and when.</param>
public sealed record CustomerEntry(
    Guid ContactId, CustomerEntryKind Kind, Money Change, PaymentMethod? Method, string? Reference, Guid? DocumentId,
    EntryStamp Stamp)
{
    /// <summary>The ID that it gets, or null for a new one.</summary>
    public Guid? EntryId { get; init; }
}
