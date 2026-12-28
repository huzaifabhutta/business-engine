namespace Engine.Runtime.Customers;

/// <summary>Why a customer's balance changed.</summary>
public enum CustomerEntryKind
{
    /// <summary>They bought something on credit.</summary>
    Sale,

    /// <summary>They returned something that was bought on credit.</summary>
    Return,

    /// <summary>They paid.</summary>
    Payment,
}
