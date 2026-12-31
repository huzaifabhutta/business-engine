using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="ChangePermissions"/>.</summary>
public sealed class ChangePermissionsHandler : CommandHandler<ChangePermissions, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(
        ChangePermissions command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var person = moment.Settings.Staff.FirstOrDefault(s => s.UserId == command.UserId)
            ?? throw new RefusedException("staff.unknown-person", "This person does not work at the site.");
        var changed = StaffPermissions.Change(person, command.Permissions, moment.Modules);
        return StaffChange.ApplyAsync(
            [.. moment.Settings.Staff.Where(s => s != person), changed], command.UserId, "staff.permissions-changed", moment, transaction, cancel);
    }
}
