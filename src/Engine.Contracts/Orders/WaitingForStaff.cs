using Engine.Contracts.Calls;

namespace Engine.Contracts.Orders;

/// <summary>What waits for the staff of a site, as the cloud knows it.</summary>
/// <param name="Orders">The orders that nobody answered yet, the oldest first.</param>
/// <param name="Calls">The calls that nobody took care of.</param>
public sealed record WaitingForStaff(IReadOnlyList<WaitingOrder> Orders, IReadOnlyList<CustomerCall> Calls);
