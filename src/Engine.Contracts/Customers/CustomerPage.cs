namespace Engine.Contracts.Customers;

/// <summary>A part of the list of customers.</summary>
/// <param name="Customers">By name.</param>
/// <param name="Next">The customer after whom the next part begins, or null at the end.</param>
/// <param name="TotalOwed">What all customers together owe.</param>
public sealed record CustomerPage(IReadOnlyList<CustomerSummary> Customers, Guid? Next, decimal TotalOwed);
