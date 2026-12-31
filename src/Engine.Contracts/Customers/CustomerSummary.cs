namespace Engine.Contracts.Customers;

/// <summary>A customer in a list.</summary>
/// <param name="ContactId">Their ID.</param>
/// <param name="Name">Their name.</param>
/// <param name="Phone">Their phone number.</param>
/// <param name="Balance">What they owe. Below zero when they paid too much.</param>
/// <param name="CreditLimit">How much they may owe, or null when they cannot buy on credit.</param>
/// <param name="SaleCount">How often they bought something.</param>
/// <param name="Net">What they bought without tax, less what they gave back.</param>
/// <param name="LastSaleAt">When they last bought something, or null.</param>
public sealed record CustomerSummary(
    Guid ContactId, string Name, string? Phone, decimal Balance, decimal? CreditLimit, int SaleCount, decimal Net, DateTimeOffset? LastSaleAt);
