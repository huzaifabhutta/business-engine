namespace Engine.Contracts.Security;

/// <summary>One permission that an owner can give or take away.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Roles">The roles that have it from the start.</param>
public sealed record PermissionInfo(string Name, IReadOnlyList<StaffRole> Roles);
