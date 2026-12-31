using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Reads what a device needs to let someone sign in. Whoever calls this must have recognised the device or the person first.</summary>
/// <param name="database">Where the settings are.</param>
/// <param name="modules">The modules of the program.</param>
public sealed class SiteInfoReader(IEngineDatabase database, ModuleHost modules)
{
    /// <summary>Reads it.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="deviceId">The device that asks.</param>
    /// <param name="ownerId">Over the internet, the person who asks. They must be an owner of the site.</param>
    /// <param name="language">The language of the person, or null for that of the site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What the device may know.</returns>
    public async Task<SiteInfo> ReadAsync(Guid businessId, Guid siteId, Guid deviceId, Guid? ownerId, string? language, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
                ?? throw new CommandRefusedException("settings.missing", "This site is not set up yet.");
            if (ownerId is { } person && !settings.IsOwner(person))
                throw new CommandRefusedException("online.owners-only", "Only owners can sign in over the internet.");
            var device = await transaction.Devices.FindAsync(deviceId, cancel).ConfigureAwait(false);
            var spoken = language ?? settings.Language;
            var active = modules.For(settings);
            return new SiteInfo(
                settings.BusinessName, settings.SiteName, spoken, active.Labels.ForScreens(spoken), settings.Modules,
                [.. settings.TaxRules.Select(r => r.Category).Distinct(StringComparer.Ordinal)],
                [.. settings.Staff.Select(s => new StaffInfo(s.UserId, s.Name, s.Role) { Permissions = StaffPermissions.Of(s, active) })])
            {
                Parts = active.Parts,
                IsStation = device?.StationCode is not null,
                IsDisplay = device?.Use == DeviceUse.Display,
                CanAskOwners = (await transaction.SyncState.ReadAsync(cancel).ConfigureAwait(false)).IsConnected,
            };
        }
    }
}
