using Engine.Contracts.Orders;

namespace App.Cloud.Guests;

/// <summary>The bill that the guest shares with everybody at the table.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="Status">How far it is.</param>
/// <param name="IsPaid">Whether they paid.</param>
/// <param name="Lines">Everything on it.</param>
internal sealed record GuestOrderView(Guid OrderId, FulfilmentStatus Status, bool IsPaid, IReadOnlyList<GuestLine> Lines);
