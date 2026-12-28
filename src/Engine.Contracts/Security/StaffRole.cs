namespace Engine.Contracts.Security;

/// <summary>What someone is trusted with.</summary>
public enum StaffRole
{
    /// <summary>Sells and counts cash.</summary>
    Operator,

    /// <summary>Also handles returns, larger discounts, devices and reports of the site.</summary>
    Manager,

    /// <summary>Also changes prices, staff and settings, and sees all sites.</summary>
    Owner,
}
