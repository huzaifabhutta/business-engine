using Engine.Contracts.Queries;

namespace Engine.Contracts.Customers;

/// <summary>Reads what a customer bought and paid.</summary>
/// <param name="ContactId">The customer.</param>
/// <param name="After">Where the part before ended, or null for the newest entries.</param>
public sealed record ReadCustomer(Guid ContactId, string? After) : IQuery<CustomerAccount>;
