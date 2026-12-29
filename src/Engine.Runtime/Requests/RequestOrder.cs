using Engine.Contracts.Commands;
using Engine.Contracts.Orders;

namespace Engine.Runtime.Requests;

/// <summary>Asks a site to make an order. Only the program in the cloud sends it, for a customer. Returns until when the site can answer.</summary>
/// <param name="Order">The order. The program gave it its ID and prices, and not the phone of the customer.</param>
public sealed record RequestOrder(OrderDraft Order) : ICommand<DateTimeOffset>
{
    /// <summary>What the phone or computer of the customer is known by, or null.</summary>
    public string? Sender { get; init; }
}
