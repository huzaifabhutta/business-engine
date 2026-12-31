namespace Engine.Contracts.Security;

/// <summary>What someone is trusted with.</summary>
public enum StaffRole
{
    /// <summary>Looks after the computer, the devices and the connection to the tax authority, and sees nothing of the business. The first, so that each later role may more.</summary>
    Technician,

    /// <summary>Sees what has to be prepared and reports what is done.</summary>
    Preparer,

    /// <summary>Takes and changes orders, and handles no money.</summary>
    Assistant,

    /// <summary>Also takes payments and counts cash.</summary>
    Operator,

    /// <summary>Also handles returns, larger discounts, devices and reports of the site.</summary>
    Manager,

    /// <summary>Also changes prices, staff and settings, and sees all sites.</summary>
    Owner,
}
