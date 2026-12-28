using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Cash that came in or went out.</summary>
/// <param name="HolderId">Who has the cash: a drawer, or a person.</param>
/// <param name="Kind">Why it moved.</param>
/// <param name="Amount">Never below zero. The kind says in which direction.</param>
/// <param name="Reason">An explanation, if one was given.</param>
/// <param name="DocumentId">The sale or credit note it belongs to.</param>
/// <param name="OrderId">The order it was paid in advance for.</param>
/// <param name="Stamp">Who and when.</param>
public sealed record CashEntry(
    Guid HolderId, CashMovementKind Kind, Money Amount, string? Reason, Guid? DocumentId, Guid? OrderId, EntryStamp Stamp);
