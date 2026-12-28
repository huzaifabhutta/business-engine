using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="RemoveStaffMember"/>.</summary>
public sealed class RemoveStaffMemberHandler : CommandHandler<RemoveStaffMember, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(
        RemoveStaffMember command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var others = moment.Settings.Staff.Where(s => s.UserId != command.UserId).ToArray();
        return others.Length == moment.Settings.Staff.Count
            ? throw new RefusedException("staff.unknown-person", "This person does not work at the site.")
            : StaffChange.ApplyAsync(others, command.UserId, "staff.removed", moment, transaction, cancel);
    }
}
