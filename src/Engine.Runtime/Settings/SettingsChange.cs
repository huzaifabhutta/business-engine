using Engine.Contracts.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Saves new settings of a site, tells the screens, and records who did it.</summary>
internal static class SettingsChange
{
    /// <summary>Checks and saves them. Every version is kept, so the number is enough to see what changed.</summary>
    /// <returns>The new version.</returns>
    public static async Task<int> ApplyAsync(
        SiteSettings settings, string action, Guid? subject, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel, object? what = null)
    {
        settings.Check();
        await EndSessionsAsync(moment.Settings, settings, transaction, cancel).ConfigureAwait(false);
        var version = await transaction.Settings.AddAsync(settings with { FormerStaff = FindFormer(moment.Settings, settings.Staff) }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, action, subject, what is null ? new { version } : new { version, what }, cancel).ConfigureAwait(false);
        return version;
    }

    /// <summary>Saves which modules and parts are used. The names stand in the audit, because the version alone would not say much there.</summary>
    /// <returns>A task that ends when it is saved.</returns>
    public static async Task SwitchAsync(
        SiteSettings settings, string action, object what, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        settings.Check();
        var version = await transaction.Settings.AddAsync(settings, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, action, null, new { version, what }, cancel).ConfigureAwait(false);
    }

    /// <summary>Whoever left can do nothing more, and whoever has another role signs in again to see its pages.</summary>
    public static async Task EndSessionsAsync(SiteSettings before, SiteSettings now, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var changed in before.Staff.Where(b => now.Staff.All(n => n.UserId != b.UserId || n.Role != b.Role)))
            await transaction.Staff.EndSessionsAsync(changed.UserId, null, cancel).ConfigureAwait(false);
    }

    private static StaffName[] FindFormer(SiteSettings before, IReadOnlyList<StaffMember> staff) =>
    [
        .. before.Staff.Select(s => new StaffName(s.UserId, s.Name)).Concat(before.FormerStaff)
            .Where(s => staff.All(now => now.UserId != s.UserId)).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.UserId),
    ];
}
