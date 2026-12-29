using Engine.Contracts.Sales;

namespace Engine.Runtime.Requests;

/// <summary>What became of something that a phone or computer asked for, until there is an order of it.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="State">What the site said.</param>
/// <param name="AnswerBy">When the customer knows at the latest.</param>
/// <param name="Reason">Why not.</param>
/// <param name="Lines">What they asked for.</param>
public sealed record SentRequest(Guid OrderId, RequestState State, DateTimeOffset AnswerBy, string? Reason, IReadOnlyList<SaleLine> Lines);
