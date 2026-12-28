using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>Replaces the content of an open order. Returns its new version.</summary>
/// <param name="Order">The whole order as it should be. Advance payments can be added, but not changed or removed.</param>
/// <param name="BasedOn">The version that was on the screen. If someone else changed the order since, the change is refused.</param>
public sealed record ChangeOrder(OrderDraft Order, int BasedOn) : ICommand<int>
{
    /// <summary>Why something is taken off. Needed when work on it was started.</summary>
    public string? Reason { get; init; }
}
