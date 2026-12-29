using Engine.Contracts.Commands;

namespace Engine.Contracts.Orders;

/// <summary>
/// Accepts or refuses an order that a customer asked for over the internet. An accepted one becomes an order of the site as soon as the cloud
/// has confirmed that the customer did not withdraw it, and that the answer was in time.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="IsAccepted">Whether the site makes it.</param>
/// <param name="Reason">Why not. The customer reads it.</param>
public sealed record AnswerRequest(Guid OrderId, bool IsAccepted, string? Reason) : ICommand<bool>;
