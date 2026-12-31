namespace Engine.Contracts.Customers;

/// <summary>What a customer bought and paid.</summary>
/// <param name="Customer">The customer.</param>
/// <param name="Entries">The newest first.</param>
/// <param name="Next">Asks for older entries, or null when there are none.</param>
public sealed record CustomerAccount(CustomerSummary Customer, IReadOnlyList<AccountEntry> Entries, string? Next);
