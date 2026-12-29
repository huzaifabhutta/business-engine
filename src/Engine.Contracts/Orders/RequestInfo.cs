namespace Engine.Contracts.Orders;

/// <summary>An order that a customer asked for over the internet.</summary>
/// <param name="Content">What the customer wants.</param>
/// <param name="RequestedAt">When they asked.</param>
/// <param name="AnswerBy">After this moment, no answer counts any more.</param>
/// <param name="IsAccepted">What the staff answered, or null if nobody did yet.</param>
public sealed record RequestInfo(OrderDraft Content, DateTimeOffset RequestedAt, DateTimeOffset AnswerBy, bool? IsAccepted);
