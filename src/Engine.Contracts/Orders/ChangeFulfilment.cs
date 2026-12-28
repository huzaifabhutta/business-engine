using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>Moves an order to its next status.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="Status">The new status.</param>
/// <param name="CashHolderId">Who now holds the goods, and the cash if it is paid on arrival.</param>
/// <param name="Reason">Needed when refusing, cancelling or failing.</param>
public sealed record ChangeFulfilment(
    Guid OrderId, FulfilmentStatus Status, Guid? CashHolderId, string? Reason) : ICommand<FulfilmentStatus>;
