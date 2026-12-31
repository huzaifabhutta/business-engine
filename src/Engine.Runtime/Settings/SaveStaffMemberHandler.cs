using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SaveStaffMember"/>.</summary>
public sealed class SaveStaffMemberHandler : CommandHandler<SaveStaffMember, int>
{
    private const int LongestName = 40;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(
        SaveStaffMember command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var name = command.Name.Trim();
        if (name.Length is 0 or > LongestName || name.Any(char.IsControl))
            throw new RefusedException("staff.name-invalid", "The name must have 1 to 40 characters.");
        var others = moment.Settings.Staff.Where(s => s.UserId != command.UserId).ToArray();

        // People choose their own name when they sign in, so two equal ones would be a guess.
        if (others.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new RefusedException("staff.name-used", "Someone at this site already has this name.");

        // What was given or taken away was meant for the old role.
        var before = moment.Settings.Staff.FirstOrDefault(s => s.UserId == command.UserId && s.Role == command.Role);
        var person = before is null ? new StaffMember(command.UserId, name, command.Role) : before with { Name = name };
        return StaffChange.ApplyAsync([.. others, person], command.UserId, "staff.saved", moment, transaction, cancel);
    }
}
