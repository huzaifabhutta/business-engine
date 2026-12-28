using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Saves the settings of a site with another staff list.</summary>
internal static class StaffChange
{
    public static async Task<int> ApplyAsync(
        IReadOnlyList<StaffMember> staff, Guid changed, string action, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = moment.Settings with { Staff = [.. staff.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.UserId)] };
        if (!settings.IsOwner(moment.Operator.UserId)) throw new RefusedException("settings.own-role", "You cannot take away your own role as an owner.");
        settings.Check();
        var version = await transaction.Settings.AddAsync(settings, cancel).ConfigureAwait(false);

        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, action, changed, new { version }, cancel).ConfigureAwait(false);
        return version;
    }
}
