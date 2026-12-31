using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Security;

/// <summary>What one person may do: what their role allows, with what an owner gave them and without what an owner took away.</summary>
internal static class StaffPermissions
{
    /// <summary>
    /// These belong to a role itself. Whoever could give away the settings could give away the whole business, and without seeing the items
    /// nobody could do anything else. The last two are only possible over the internet, where only owners come in.
    /// </summary>
    private static readonly string[] Fixed =
        [EnginePermissions.Everyone, EnginePermissions.Prepare, EnginePermissions.ChangeSettings, EnginePermissions.ViewAllSites, EnginePermissions.ManageSettlements];

    /// <summary>Whether a person always has exactly what the role says.</summary>
    /// <param name="role">The role.</param>
    /// <returns>True for owners, who could lock themselves out, and technicians, who see nothing of the business.</returns>
    public static bool IsFixed(StaffRole role) => role is StaffRole.Owner or StaffRole.Technician;

    public static bool Allows(StaffMember person, string permission, ActiveModules modules)
    {
        var byRole = RolePermissions.Has(person.Role, permission) || modules.Allows(person.Role, permission);
        if (IsFixed(person.Role) || Fixed.Contains(permission)) return byRole;
        return byRole ? !person.Taken.Contains(permission) : person.Given.Contains(permission);
    }

    /// <summary>Everything that a person may do now.</summary>
    /// <param name="person">The person.</param>
    /// <param name="modules">The modules that are switched on.</param>
    /// <returns>The names of the permissions.</returns>
    public static IReadOnlyList<string> Of(StaffMember person, ActiveModules modules) => [.. All(modules).Where(p => Allows(person, p, modules))];

    /// <summary>What an owner can give or take away.</summary>
    /// <param name="modules">The modules that are switched on.</param>
    /// <returns>The names of the permissions.</returns>
    public static IEnumerable<string> Changeable(ActiveModules modules) => All(modules).Except(Fixed);

    /// <summary>Works out what differs from the role, so that a person still gets what a later version adds to the role.</summary>
    /// <param name="person">The person as they are now.</param>
    /// <param name="wanted">Everything that they shall be allowed.</param>
    /// <param name="modules">The modules that are switched on.</param>
    /// <returns>The person with the new permissions.</returns>
    public static StaffMember Change(StaffMember person, IReadOnlyList<string> wanted, ActiveModules modules)
    {
        if (IsFixed(person.Role)) throw new RefusedException("staff.permissions-fixed", "Owners and technicians always have the permissions of their role.");
        var known = Changeable(modules).ToArray();
        if (wanted.FirstOrDefault(p => !known.Contains(p)) is { } unknown)
            throw new RefusedException("staff.permission-unknown", $"The permission '{unknown}' cannot be given to anyone.");

        // What belongs to a module that is switched off now stays as it was, for the day when it is switched on again.
        var byRole = known.Where(p => RolePermissions.Has(person.Role, p) || modules.Allows(person.Role, p)).ToArray();
        return person with
        {
            Given = [.. person.Given.Except(known), .. known.Except(byRole).Where(wanted.Contains)],
            Taken = [.. person.Taken.Except(known), .. byRole.Except(wanted)],
        };
    }

    private static IEnumerable<string> All(ActiveModules modules) => RolePermissions.Of(StaffRole.Owner).Concat(modules.Permissions).Distinct();
}
