using Engine.Contracts.Queries;

namespace Engine.Contracts.Customers;

/// <summary>Lists customers by name, with what they bought and what they owe.</summary>
/// <param name="Text">Parts of the name or phone number, or empty for everyone.</param>
/// <param name="IsOwing">Whether to list only those who owe something.</param>
/// <param name="After">The last customer of the part before, or null for the beginning.</param>
public sealed record ListCustomers(string Text, bool IsOwing, Guid? After) : IQuery<CustomerPage>;
