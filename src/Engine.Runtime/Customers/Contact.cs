using Engine.Core.Amounts;

namespace Engine.Runtime.Customers;

/// <summary>A person or company the business deals with.</summary>
/// <param name="ContactId">Their ID.</param>
/// <param name="Name">Their name.</param>
/// <param name="Phone">Their phone number, if known.</param>
public sealed record Contact(Guid ContactId, string Name, string? Phone)
{
    /// <summary>The most they may owe, or null when they cannot buy on credit.</summary>
    public Money? CreditLimit { get; init; }
}
