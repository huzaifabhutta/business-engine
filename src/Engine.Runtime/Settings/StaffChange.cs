using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Saves the settings of a site with another staff list.</summary>
internal static class StaffChange
{
    public static Task<int> ApplyAsync(
        IReadOnlyList<StaffMember> staff, Guid changed, string action, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (before, now) = (moment.Settings.Staff.FirstOrDefault(s => s.UserId == changed), staff.FirstOrDefault(s => s.UserId == changed));
        var settings = moment.Settings with { Staff = [.. staff.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.UserId)] };
        if (!settings.IsOwner(moment.Operator.UserId)) throw new RefusedException("settings.own-role", "You cannot take away your own role as an owner.");
        return SettingsChange.ApplyAsync(settings, action, changed, moment, transaction, cancel, new { before, now });
    }
}
