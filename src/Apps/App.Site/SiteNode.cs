using System.Net;
using App.Screens;
using App.Shipped;
using App.Site.Backups;
using App.Site.Health;
using App.Site.Licences;
using App.Site.Live;
using App.Site.Logs;
using App.Site.Practice;
using App.Site.Printing;
using App.Site.Recovery;
using App.Site.Registration;
using App.Site.Sharing;
using App.Site.Sharing.Encryption;
using App.Site.Updates;
using App.Updates.Exchange;
using App.Web;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Core.Taxes;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Site;

/// <summary>
/// The engine of one site with its database and API. It can be started by the Windows app, which then uses <see cref="Engine"/>
/// directly, or run by itself as a program or Windows service.
/// </summary>
public sealed partial class SiteNode : IAsyncDisposable
{
    /// <summary>More than any real order needs, and too little to fill the memory.</summary>
    private const long LargestRequest = 1_000_000;

    private static readonly TimeSpan UntilSetUp = TimeSpan.FromMilliseconds(500);

    /// <summary>How long devices may finish what they began when they cannot connect any more.</summary>
    private static readonly TimeSpan UntilClosed = TimeSpan.FromSeconds(3);

    private readonly DataFolder _folder;
    private readonly WebApplication _web;
    private readonly string _source;
    private readonly EngineApi? _api;
    private readonly QueryEngine? _queries;
    private readonly IReadOnlyList<IAsyncDisposable> _background;
    private readonly Lazy<Task> _stopped;

    private SiteNode(DataFolder folder, string source, WebApplication web, SiteSharing sharing, EngineApi? api, QueryEngine? queries, IReadOnlyList<IAsyncDisposable> background)
    {
        (_folder, _source, _web, Sharing, _api, _queries, _background) = (folder, source, web, sharing, api, queries, [sharing, .. background]);
        _stopped = new(EndAsync);
    }

    private static Task Never { get; } = Task.Delay(Timeout.Infinite);

    /// <summary>What is damaged in the database, or null if nothing is. A damaged node only shows what to do.</summary>
    public string? Damage { get; private init; }

    /// <summary>Carries out commands. Screens learn about each one.</summary>
    /// <exception cref="InvalidOperationException">The database is damaged.</exception>
    public IEngine Engine => _api?.Engine ?? throw new InvalidOperationException($"The database is damaged: {Damage}");

    /// <summary>Answers queries.</summary>
    /// <exception cref="InvalidOperationException">The database is damaged.</exception>
    public IEngineQueries Queries => _queries ?? throw new InvalidOperationException($"The database is damaged: {Damage}");

    /// <summary>The printers of this computer, or null if the database is damaged.</summary>
    internal SitePrinting? Printing { get; private init; }

    /// <summary>The backups of each night, or null if the database is damaged.</summary>
    internal BackupFolder? Backups { get; private init; }

    /// <summary>The test database beside this one, or null if the database is damaged.</summary>
    internal TestDatabase? Test { get; private init; }

    /// <summary>Tells every screen that it closes soon, so that it goes back to real sales.</summary>
    internal void SayClosing() => _api?.SayClosing();

    /// <summary>Where it listens.</summary>
    public Uri Address => new(_web.Urls.First());

    /// <summary>Whether other devices can connect.</summary>
    internal SiteSharing Sharing { get; }

    /// <summary>What other devices open to connect, or null if only this computer can.</summary>
    public string? AddressForOthers => Sharing.Info.Address;

    /// <summary>Prepares the database and starts to listen.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>The node. Dispose it to stop.</returns>
    public static async Task<SiteNode> StartAsync(SiteNodeOptions options, CancellationToken cancel = default)
    {
        var folder = DataFolder.Open(options.DataFolder, options.Protection);
        var source = new SqliteConnectionStringBuilder { DataSource = folder.Database }.ConnectionString;
        WebApplication? web = null;
        SitePrinting? printing = null;
        SiteSharing? sharing = null;
        try
        {
            var (ids, errors) = (new SystemIdSource(options.Time), new ErrorCounter(options.Time));
            var nodeId = folder.ReadNodeId(ids);
            var backups = new BackupFolder(options.BackupFolder ?? folder.Backups);
            if (await FindDamageAsync(folder, source, backups, cancel).ConfigureAwait(false) is { } damage)
            {
                web = CreateWeb(options, folder, errors);
                var log = web.Services.GetRequiredService<ILogger<SiteNode>>();
                LogDamage(log, damage);
                var newest = backups.List() is [var first, ..] ? first : null;
                sharing = new SiteSharing(folder, options, web.Services.GetRequiredService<ILogger<SiteSharing>>());
                var (replacing, restoring) = (new SiteRegistration(null, folder, options), new RecoveryDoor(null, folder, backups, options, log));
                await OpenAsync(pages =>
                {
                    if (ReferenceEquals(pages, web))
                    {
                        PartsWatch.Map(web, _ => Task.FromResult(PartsWatch.Damaged()));
                        replacing.Map(web);
                        restoring.Map(web);
                    }

                    ScreenPages.MapDamaged(pages, new DamageInfo(damage, newest?.MadeAt, options.Cloud is not null), options.Pages);
                }).ConfigureAwait(false);
                return new SiteNode(folder, source, web, sharing, null, null, [replacing, restoring]) { Damage = damage, LiveReady = Task.WhenAny(replacing.Ready, restoring.Ready) };
            }

            var modules = new ModuleHost(options.Modules);
            var database = new SqliteDatabase(source, nodeId, options.Time, ids) { WaitsForDisk = options.WaitsForDisk };
            await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);

            web = CreateWeb(options, folder, errors);
            var notices = new LoggedNotices(web.Services.GetRequiredService<ILogger<LoggedNotices>>());
            printing = new SitePrinting(folder, options, web.Services.GetRequiredService<ILogger<SitePrinting>>());
            sharing = new SiteSharing(folder, options, web.Services.GetRequiredService<ILogger<SiteSharing>>());
            var shared = sharing;
            var (wish, renewLicence) = (new Wish(), new Wish());
            var live = new LiveStart(database, folder, options, modules);
            var test = new TestDatabase(database, folder, options, web.Services.GetRequiredService<ILogger<TestDatabase>>());
            sharing.WhenOpened = test.Share;
            var computerKey = folder.FindComputerKey(options.LicenceKeys);
            var licences = computerKey is null ? null : new LicenceGuard(options.LicenceKeys, computerKey);
            var commands = SiteEngine.Create(database, options, modules, notices, printing, sharing, wish, options.RealFolder is null ? live : null, test, licences, renewLicence, folder);
            var queries = new QueryEngine(database, options.Time, modules, [.. EngineHandlers.CreateQueries(modules, options.Connectors, licences), new ReadPrintersHandler(printing), new DrawSampleReceiptHandler(), new ListLocalPrintersHandler(options.Spooler), new FindPrintersHandler(new PrinterSearch(printing, options)), new ReadSharingHandler(sharing), new ReadTestDatabaseHandler(test), new ReadSupportReportHandler(folder.Database, folder.Logs, options)]);
            var api = new EngineApi(commands, queries, database, modules, options.Time, web.Services.GetRequiredService<ILogger<EngineApi>>(),
                carriedOut: printing.Note);
            if (!options.IsTrial)
            {
                printing.Start(async stop =>
                {
                    (Guid BusinessId, Guid SiteId)? site;
                    while ((site = await database.FindSiteAsync(stop).ConfigureAwait(false)) is null) await Task.Delay(UntilSetUp, stop).ConfigureAwait(false);
                    return new PrintSource(database, api.Engine, modules, new PrintSite(site.Value.BusinessId, site.Value.SiteId, nodeId), ids, options.Time, api.NextChangeAsync);
                });
            }

            NightlyBackup? backup = null;
            LicenceRenewal? renewal = null;
            var parts = new PartsWatch(database, printing, sharing, backups, () => backup?.Problem, (licences, () => renewal?.Problem), folder.FindCloudKey, options);
            var key = options.Cloud is null ? null : folder.FindCloudKey();
            var registration = new SiteRegistration(database, folder, options);
            var recovery = options is { RealFolder: null, IsTrial: false } ? new RecoveryDoor(database, folder, backups, options, web.Services.GetRequiredService<ILogger<RecoveryDoor>>()) : null;
            async Task<StartInfo?> FindStartAsync(CancellationToken stop) => await database.FindSiteAsync(stop).ConfigureAwait(false) is not { } site ? null :
                new StartInfo(site.BusinessId, site.SiteId, shared.Info.Address, options.Cloud?.GetLeftPart(UriPartial.Authority))
                {
                    IsTest = await database.FindModeAsync(stop).ConfigureAwait(false) == OperatingMode.Test,
                    IsClosing = api.IsClosing,
                    OtherDatabase = (options.RealPort ?? test.Port) - new Uri(web.Urls.First()).Port,
                };
            await OpenAsync(pages =>
            {
                api.Map(pages, pages.Lifetime.ApplicationStopping);
                if (ReferenceEquals(pages, web))
                {
                    PartsWatch.Map(web, parts.LookAsync);
                    registration.Map(web);
                    recovery?.Map(web);
                }

                ScreenPages.Map(pages, FindStartAsync, options.Applications, options.Pages);
            }).ConfigureAwait(false);
            if (options.IsTrial) return new SiteNode(folder, source, web, sharing, api, queries, [registration, printing]) { Printing = printing };

            var sending = options.Cloud is { } cloud && key is not null
                ? new CloudSending(database, api.Engine, api.NextChangeAsync, cloud, nodeId, key, options.Time, web.Services.GetRequiredService<ILogger<CloudSending>>()) : null;
            var taxes = options.RealFolder is not null ? null : new TaxSending(
                database, api.Engine, api.NextChangeAsync, options.Connectors, nodeId, ids, options.TaxTimes, web.Services.GetRequiredService<ILogger<TaxSending>>());
            var secrets = new SystemSecretSource();
            backup = new NightlyBackup(
                database, backups, () => new BackupMaker(source, folder.WorkFile, backups, folder.ReadRecoveryKey(secrets), secrets, options.ReadFreeSpace),
                options.BackupTimes, options.Time, web.Services.GetRequiredService<ILogger<NightlyBackup>>(), wish);
            var health = new HealthWatch(
                database, () => HealthWatch.Look(folder.Database, options.ReadFreeSpace, backups, backup.Problem, errors.CountLastDay(), options.Time.GetUtcNow()),
                options.HealthTimes, options.Time, web.Services.GetRequiredService<ILogger<HealthWatch>>());

            // Only the launcher can install one. It has to stop before the backup that it uses.
            var updates = options is { EndsWithInput: true, RealFolder: null }
                ? new UpdateWatch(new UpdateFolder(options.DataFolder), database, backup, options, web.Services.GetRequiredService<ILogger<UpdateWatch>>()) : null;
            var download = options is { EndsWithInput: true, Programs: not null, Cloud: not null } && key is not null
                ? new UpdateDownload(database, options, nodeId, key, web.Services.GetRequiredService<ILogger<UpdateDownload>>()) : null;
            if (options.RealFolder is null) test.Start(new Uri(web.Urls.First()).Port);
            renewal = options is { Cloud: { } service, RealFolder: null } && computerKey is not null
                ? new LicenceRenewal(database, api.Engine, service, nodeId, (folder.FindCloudKey, computerKey), options.Time, renewLicence, options.LicencePause, web.Services.GetRequiredService<ILogger<LicenceRenewal>>()) : null;
            var recoveryKey = options is { Cloud: { } keeper, RealFolder: null }
                ? new RecoveryKeySending(
                    database, (keeper, nodeId, folder.FindCloudKey), () => folder.ReadRecoveryKey(secrets), options.Time, options.LicencePause, web.Services.GetRequiredService<ILogger<RecoveryKeySending>>())
                : null;
            IAsyncDisposable?[] background = [recoveryKey, registration, recovery, test, updates, download, health, backup, taxes, printing, sending, renewal];
            return new SiteNode(folder, source, web, sharing, api, queries, [.. background.OfType<IAsyncDisposable>()]) { Printing = printing, Backups = backups, Test = test, UpdateReady = updates?.Ready, LiveReady = Task.WhenAny(live.Ready, registration.Ready, recovery?.Ready ?? Never) };
        }
        catch (IOException problem) when (problem.InnerException is AddressInUseException)
        {
            await StopAsync().ConfigureAwait(false);
            throw new IOException(
                $"Another program already uses {options.Address}. If it is this one, open that address in the browser. Otherwise choose another one with --address.", problem);
        }
        catch
        {
            await StopAsync().ConfigureAwait(false);
            throw;
        }

        // The same pages at every address, of which the own one comes first.
        async Task OpenAsync(Action<WebApplication> map)
        {
            map(web);
            await web.StartAsync(cancel).ConfigureAwait(false);
            var log = web.Services.GetRequiredService<ILoggerFactory>();
            await sharing.StartAsync(new Uri(web.Urls.First()).Port, (address, authority) =>
            {
                var certificate = new SiteCertificate(authority, address.Address, options.Time);
                var encrypted = CreateDoor(address.EncryptedPort, log, address.Address, certificate);
                map(encrypted);
                var open = CreateDoor(address.OpenPort, log, address.Address, null);
                ScreenPages.MapOffer(open, new OfferInfo(address.Encrypted, authority.Name, authority.Fingerprint), authority.File);

                // A tablet that sees the open one can go on at once.
                return [encrypted, open];
            }).ConfigureAwait(false);
        }

        async Task StopAsync()
        {
            if (sharing is not null) await sharing.DisposeAsync().ConfigureAwait(false);
            if (printing is not null) await printing.DisposeAsync().ConfigureAwait(false);
            if (web is not null) await web.DisposeAsync().ConfigureAwait(false);
            Close(source, folder);
        }
    }

    /// <summary>Ends when the launcher should install an update now, or null if there is no launcher.</summary>
    internal Task? UpdateReady { get; private init; }

    /// <summary>Ends when an owner went live, or when all records of another computer are here. Then the node has to be started again, and begins with the real database.</summary>
    internal Task LiveReady { get; private init; } = Never;

    /// <summary>Waits until Windows, or someone at the keyboard, stops the program.</summary>
    /// <returns>A task that ends then.</returns>
    public Task WaitForStopAsync() => _web.WaitForShutdownAsync();

    /// <summary>Stops the node. Whoever stops it once more waits for the same end.</summary>
    /// <returns>A task that ends when everything is stopped.</returns>
    public ValueTask DisposeAsync() => new(_stopped.Value);

    private async Task EndAsync()
    {
        try
        {
            await EndFromAsync(0).ConfigureAwait(false);
            await _web.StopAsync().ConfigureAwait(false);
        }
        finally
        {
            // Whatever went wrong, the next start needs the address and the folder.
            await _web.DisposeAsync().ConfigureAwait(false);
            _api?.Dispose();
            Close(_source, _folder);
        }
    }

    /// <summary>Ends one after the other, also if one of them fails.</summary>
    private async Task EndFromAsync(int first)
    {
        if (first == _background.Count) return;
        try
        {
            await _background[first].DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await EndFromAsync(first + 1).ConfigureAwait(false);
        }
    }

    /// <summary>Checks the database before anything uses it. A file that is gone although there are backups is damage too, not a new site.</summary>
    private static async Task<string?> FindDamageAsync(DataFolder folder, string source, BackupFolder backups, CancellationToken cancel)
    {
        if (new FileInfo(folder.Database) is not { Exists: true, Length: > 0 }) return backups.List().Count > 0 ? "The file of the database is empty or missing." : null;
        return await SqliteDatabase.FindDamageAsync(source, cancel).ConfigureAwait(false);
    }

    private static void Close(string source, DataFolder folder)
    {
        // Kept connections would hold on to the files, so that nobody could move or restore them.
        using (var connection = new SqliteConnection(source)) SqliteConnection.ClearPool(connection);
        folder.Dispose();
    }

    /// <summary>What the API of the program offers, with all its modules.</summary>
    internal static IReadOnlyList<Operation> DescribeOperations()
    {
        var modules = new ModuleHost(ShippedModules.All);
        return OperationList.Create(
            new CommandEngine(
                null!, TimeProvider.System, modules,
                SiteEngine.CreateHandlers(new SystemIdSource(TimeProvider.System), new LoggedNotices(null), modules, TimeProvider.System, []).Concat(SiteEngine.CreatePrinterHandlers(null!, false)).Append(new ShareOverNetworkHandler(null!)).Append(new MakeBackupHandler(null!)).Append(new RenewLicenceHandler(null!)).Append(new OpenTestDatabaseHandler(null!))).Handlers,
            new QueryEngine(null!, TimeProvider.System, modules, [.. EngineHandlers.CreateQueries(modules), new ReadPrintersHandler(null!), new DrawSampleReceiptHandler(), new ListLocalPrintersHandler(null), new FindPrintersHandler(null!), new ReadSharingHandler(null!), new ReadTestDatabaseHandler(null!), new ReadSupportReportHandler(null!, null!, new SiteNodeOptions("."))]), null!);
    }

    private static WebApplication CreateWeb(SiteNodeOptions options, DataFolder folder, ErrorCounter errors)
    {
        var builder = CreateBuilder();
        builder.WebHost.UseUrls(options.OwnAddress);
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddProvider(new LogFileProvider(folder.Logs, options.Time, errors));
        return builder.Build();
    }

    /// <summary>One more address, for other devices. It begins and ends while the program goes on.</summary>
    private static WebApplication CreateDoor(int port, ILoggerFactory log, IPAddress address, SiteCertificate? certificate)
    {
        var builder = CreateBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(address, port, listen =>
        {
            if (certificate is null) return;

            // The first one is made now, so that no tablet waits for it.
            certificate.Get();
            listen.UseHttps(new HttpsConnectionAdapterOptions { ServerCertificateSelector = (_, _) => certificate.Get() });
        }));
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton<IHostLifetime, NoLifetime>();
        builder.Services.Configure<HostOptions>(host => host.ShutdownTimeout = UntilClosed);
        return builder.Build();
    }

    private static WebApplicationBuilder CreateBuilder()
    {
        // A service starts in a folder of Windows, so the program names its own.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = LargestRequest;
        });
        return builder;
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "The database is damaged, so nothing can be sold: {Damage}")]
    private static partial void LogDamage(ILogger log, string damage);
}
