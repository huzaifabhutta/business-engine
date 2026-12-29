using Engine.Contracts.Orders;

namespace Engine.Runtime.Requests;

/// <summary>What the cloud tells the site about a request.</summary>
/// <param name="Content">What the customer wants.</param>
/// <param name="RequestedAt">When they asked.</param>
/// <param name="AnswerBy">After this moment, no answer counts any more.</param>
/// <param name="IsAccepted">Whether the answer of the site counted. From then on the order belongs to the site, which has to create it.</param>
public sealed record ListedRequest(OrderDraft Content, DateTimeOffset RequestedAt, DateTimeOffset AnswerBy, bool IsAccepted)
{
    /// <summary>What the phone or computer of the customer is known by, or null.</summary>
    public string? Sender { get; init; }
}
