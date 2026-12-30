namespace Modules.Restaurant.Kitchen;

/// <summary>The orders of one waiter in some days.</summary>
/// <param name="WaiterId">The waiter.</param>
/// <param name="Sent">How many orders went to a kitchen.</param>
/// <param name="Cancelled">In how many something was cancelled after that.</param>
internal sealed record WaiterOrders(Guid WaiterId, int Sent, int Cancelled);
