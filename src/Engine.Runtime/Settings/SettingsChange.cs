using Engine.Contracts.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Saves new settings of a site, tells the screens, and records who did it.</summary>
internal static class SettingsChange
{
    /// <summary>Checks and saves them. Every version is kept, so the number is enough to see what changed.</summary>
    /// <returns>The new version.</returns>
    public static async Task<int> ApplyAsync(
        SiteSettings settings, string action, Guid? subject, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        settings.Check();
        // Whoever left can do nothing more, and whoever has another role signs in again to see its pages.
        foreach (var changed in moment.Settings.Staff.Where(s => settings.Staff.All(now => now.UserId != s.UserId || now.Role != s.Role)))
            await transaction.Staff.EndSessionsAsync(changed.UserId, null, cancel).ConfigureAwait(false);

        var version = await transaction.Settings.AddAsync(settings with { FormerStaff = FindFormer(moment.Settings, settings.Staff) }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, action, subject, new { version }, cancel).ConfigureAwait(false);
        return version;
    }

    private static StaffName[] FindFormer(SiteSettings before, IReadOnlyList<StaffMember> staff) =>
    [
        .. before.Staff.Select(s => new StaffName(s.UserId, s.Name)).Concat(before.FormerStaff)
            .Where(s => staff.All(now => now.UserId != s.UserId)).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.UserId),
    ];
}
