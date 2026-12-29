using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;

namespace Engine.Runtime.Requests;

/// <summary>Asks a site to make what a customer chose on their own phone. Only the program in the cloud sends it. Returns until when the site can answer.</summary>
/// <param name="OrderId">The ID that the order gets.</param>
/// <param name="Channel">Where it comes from.</param>
/// <param name="Fulfilment">How it reaches the customer.</param>
/// <param name="Attributes">Named values that only the modules understand. The program chose them, and not the phone.</param>
/// <param name="Choices">What the customer chose.</param>
public sealed record RequestChoices(
    Guid OrderId, string Channel, Fulfilment Fulfilment, IReadOnlyDictionary<string, string>? Attributes, IReadOnlyList<CatalogChoice> Choices) : ICommand<DateTimeOffset>
{
    /// <summary>What the phone or computer of the customer is known by, or null.</summary>
    public string? Sender { get; init; }
}
