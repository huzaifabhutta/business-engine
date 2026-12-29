using Engine.Contracts.Orders;

namespace Engine.Runtime.Requests;

/// <summary>What a customer sees of their order.</summary>
/// <param name="State">Whether the site makes it.</param>
/// <param name="AnswerBy">Until when the site can answer.</param>
/// <param name="Reason">Why the site does not make it, or null.</param>
/// <param name="Progress">How far the site is, or null until the cloud has heard of it.</param>
public sealed record RequestStatus(RequestState State, DateTimeOffset AnswerBy, string? Reason, FulfilmentStatus? Progress);
