using Engine.Contracts.Security;

namespace Engine.Runtime.Security;

/// <summary>What each role may do, as in specification section 11.</summary>
public static class RolePermissions
{
    private static readonly string[] Technician = [EnginePermissions.Everyone, EnginePermissions.ManageDevices, EnginePermissions.ConnectTax];
    private static readonly string[] Operator = [EnginePermissions.Everyone, EnginePermissions.Prepare, EnginePermissions.Sell];

    private static readonly string[] Manager =
    [
        .. Operator, EnginePermissions.LargeDiscount, EnginePermissions.Return, EnginePermissions.CancelStarted, EnginePermissions.OldReceipts,
        EnginePermissions.ChangeStock, EnginePermissions.ManageDevices, EnginePermissions.ManageTax, EnginePermissions.ConnectTax, EnginePermissions.OpenTestDatabase,
        EnginePermissions.ViewReports,
    ];

    private static readonly string[] Owner = [.. Manager, EnginePermissions.ViewAllSites, EnginePermissions.ManageSettlements, EnginePermissions.ChangeSettings];

    /// <summary>Tells whether a role has a permission.</summary>
    /// <param name="role">The role.</param>
    /// <param name="permission">The name of the permission.</param>
    /// <returns>True when it is allowed.</returns>
    public static bool Has(StaffRole role, string permission) => (role switch
    {
        StaffRole.Technician => Technician,
        StaffRole.Operator => Operator,
        StaffRole.Manager => Manager,
        StaffRole.Owner => Owner,
        _ => [],
    }).Contains(permission);
}
