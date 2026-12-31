namespace Engine.Contracts.Customers;

/// <summary>What happened between a customer and the business.</summary>
public enum AccountEntryKind
{
    /// <summary>They bought something.</summary>
    Sale,

    /// <summary>They gave something back.</summary>
    Return,

    /// <summary>They paid what they owed.</summary>
    Payment,
}
