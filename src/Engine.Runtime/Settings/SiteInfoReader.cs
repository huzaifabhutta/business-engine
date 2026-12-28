using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Reads what a device needs to let someone sign in. Whoever calls this must have recognised the device first.</summary>
/// <param name="database">Where the settings are.</param>
/// <param name="modules">The modules of the program.</param>
public sealed class SiteInfoReader(IEngineDatabase database, ModuleHost modules)
{
    /// <summary>Reads it.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What the device may know.</returns>
    public async Task<SiteInfo> ReadAsync(Guid businessId, Guid siteId, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
                ?? throw new CommandRefusedException("settings.missing", "This site is not set up yet.");
            return new SiteInfo(
                settings.BusinessName, settings.SiteName, settings.Language, modules.For(settings).Labels.ForScreens(settings.Language), settings.Modules,
                [.. settings.Staff.Select(s => new StaffInfo(s.UserId, s.Name, s.Role))]);
        }
    }
}
