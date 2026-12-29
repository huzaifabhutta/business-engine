using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Requests;

/// <summary>An order that a phone or computer asked for, or for a part of it. It has everything that others added.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="Status">How far it is.</param>
/// <param name="IsPaid">Whether it became a sale.</param>
/// <param name="Lines">Everything in it.</param>
public sealed record SharedOrder(Guid OrderId, FulfilmentStatus Status, bool IsPaid, IReadOnlyList<SaleLine> Lines);
