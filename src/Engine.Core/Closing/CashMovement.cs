using Engine.Core.Amounts;

namespace Engine.Core.Closing;

/// <summary>Cash that came to a holder or left them.</summary>
/// <param name="HolderId">The drawer, person or company responsible for the cash.</param>
/// <param name="Kind">Why it moved.</param>
/// <param name="Amount">Never negative. The kind decides the direction.</param>
public sealed record CashMovement(Guid HolderId, CashMovementKind Kind, Money Amount);
