using App.Site.Backups;
using App.Site.Licences;
using App.Site.Logs;
using App.Site.Practice;
using App.Site.Printing;
using App.Site.Sharing;
using Engine.Contracts.Tax;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage;

namespace App.Site;

/// <summary>Puts the engine together for one site.</summary>
internal static class SiteEngine
{
    /// <summary>The engine on a database.</summary>
    /// <param name="database">The database.</param>
    /// <param name="options">How the program was started.</param>
    /// <param name="modules">The modules of the program.</param>
    /// <param name="notices">Where warnings go.</param>
    /// <param name="printing">The printers, or null if this program only repairs something.</param>
    /// <param name="sharing">Lets other devices connect, or null for the same reason.</param>
    /// <param name="wish">Takes the wish for a backup, or null for the same reason.</param>
    /// <param name="live">Begins the real records, or null for the same reason.</param>
    /// <param name="test">The test database beside a real one, or null for the same reason.</param>
    /// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
    /// <param name="renewal">Takes the wish for a new licence, or null for the same reason as the backup.</param>
    /// <param name="folder">Holds the key of a computer that was connected before its setup, or null for the same reason.</param>
    /// <returns>The engine.</returns>
    public static CommandEngine Create(SqliteDatabase database, SiteNodeOptions options, ModuleHost modules, LoggedNotices notices, SitePrinting? printing = null, SiteSharing? sharing = null, Wish? wish = null, ILiveStart? live = null, TestDatabase? test = null, LicenceGuard? licences = null, Wish? renewal = null, DataFolder? folder = null) =>
        new(database, options.Time, modules,
        [
            .. CreateHandlers(new SystemIdSource(options.Time), notices, modules, options.Time, options.Connectors, options.PinRounds, live, licences)
                .Select(h => h is SetUpSiteHandler setUp ? new OnlySiteHandler(setUp, database, folder) : h),
            .. printing is null ? [] : CreatePrinterHandlers(printing, options.Spooler is not null),
            .. sharing is null ? Array.Empty<ICommandHandler>() : [new ShareOverNetworkHandler(sharing)],
            .. wish is null ? Array.Empty<ICommandHandler>() : [new MakeBackupHandler(wish)],
            .. renewal is null ? Array.Empty<ICommandHandler>() : [new RenewLicenceHandler(renewal)],
            .. test is null ? Array.Empty<ICommandHandler>() : [new OpenTestDatabaseHandler(test)],
        ]);

    /// <summary>What this program does besides the engine. The engine checks who may do it, and knows nothing about printers.</summary>
    public static IReadOnlyList<ICommandHandler> CreatePrinterHandlers(SitePrinting printing, bool hasLocalPrinters) =>
        [new SavePrintersHandler(printing, hasLocalPrinters), new PrintTestPageHandler(printing)];

    /// <summary>Everything that the engine can carry out at a site.</summary>
    public static IReadOnlyList<ICommandHandler> CreateHandlers(
        IIdSource ids, LoggedNotices notices, ModuleHost modules, TimeProvider time, IReadOnlyList<ITaxConnector> connectors, int pinRounds = PinHasher.StandardRounds, ILiveStart? live = null,
        LicenceGuard? licences = null)
    {
        var secrets = new SystemSecretSource();
        return EngineHandlers.CreateAll(ids, secrets, new PinHasher(secrets, pinRounds), notices, modules, time, connectors, live, licences);
    }
}
