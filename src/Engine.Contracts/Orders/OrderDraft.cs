using Engine.Contracts.Sales;

namespace Engine.Contracts.Orders;

/// <summary>A new order.</summary>
/// <param name="OrderId">The new order's ID.</param>
/// <param name="Channel">Set by the module that placed the order, for example "counter" or "web".</param>
/// <param name="Lines">What is ordered.</param>
/// <param name="Fulfilment">How it reaches the customer.</param>
/// <param name="Advances">Money received before the sale is completed.</param>
/// <param name="Attributes">Named values that only the modules understand.</param>
public sealed record OrderDraft(
    Guid OrderId, string Channel, IReadOnlyList<SaleLine> Lines, Fulfilment Fulfilment, IReadOnlyList<Payment> Advances,
    IReadOnlyDictionary<string, string>? Attributes = null);
