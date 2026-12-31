namespace Engine.Contracts.Security;

/// <summary>Someone who can sign in.</summary>
/// <param name="UserId">Their ID.</param>
/// <param name="Name">Their name.</param>
/// <param name="Role">What they may do.</param>
public sealed record StaffInfo(Guid UserId, string Name, StaffRole Role)
{
    /// <summary>The names of everything that this person may do. The engine checks it again with each command.</summary>
    public IReadOnlyList<string> Permissions { get; init; } = [];

    /// <summary>Tells whether the person has a permission.</summary>
    /// <param name="permission">The name of the permission.</param>
    /// <returns>True when it is allowed.</returns>
    public bool May(string permission) => Permissions.Contains(permission);
}
