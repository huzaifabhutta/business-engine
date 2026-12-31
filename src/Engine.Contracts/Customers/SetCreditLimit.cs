using Engine.Contracts.Commands;

namespace Engine.Contracts.Customers;

/// <summary>Decides how much a customer may owe. Returns the ID of the customer.</summary>
/// <param name="ContactId">The customer.</param>
/// <param name="Limit">The most they may owe, or null when they cannot buy on credit. What they owe already stays.</param>
public sealed record SetCreditLimit(Guid ContactId, decimal? Limit) : ICommand<Guid>;
