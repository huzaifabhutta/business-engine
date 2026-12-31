using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Answers <see cref="ReadPermissions"/>.</summary>
public sealed class ReadPermissionsHandler : QueryHandler<ReadPermissions, IReadOnlyList<PermissionInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override Task<IReadOnlyList<PermissionInfo>> HandleAsync(
        ReadPermissions query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult<IReadOnlyList<PermissionInfo>>([.. StaffPermissions.Changeable(moment.Modules).Select(p => new PermissionInfo(p,
            [.. Enum.GetValues<StaffRole>().Where(r => RolePermissions.Has(r, p) || moment.Modules.Allows(r, p))]))]);
}
