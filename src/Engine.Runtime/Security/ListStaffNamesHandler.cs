using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Security;

/// <summary>Answers <see cref="ListStaffNames"/>.</summary>
public sealed class ListStaffNamesHandler : QueryHandler<ListStaffNames, IReadOnlyList<StaffName>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Prepare;

    /// <inheritdoc/>
    protected override Task<IReadOnlyList<StaffName>> HandleAsync(
        ListStaffNames query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult<IReadOnlyList<StaffName>>([.. moment.Settings.Staff.Select(s => new StaffName(s.UserId, s.Name)), .. moment.Settings.FormerStaff]);
}
