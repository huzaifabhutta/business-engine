using App.Screens;
using App.Site.Backups;
using App.Site.Logs;
using App.Web;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Tax;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Site;

/// <summary>
/// The engine of one site with its database and API. It can be started by the Windows app, which then uses <see cref="Engine"/>
/// directly, or run by itself as a program or Windows service.
/// </summary>
public sealed class SiteNode : IAsyncDisposable
{
    /// <summary>More than any real order needs, and too little to fill the memory.</summary>
    private const long LargestRequest = 1_000_000;

    private readonly DataFolder _folder;
    private readonly WebApplication _web;
    private readonly EngineApi _api;
    private readonly string _source;
    private readonly CloudSending? _sending;
    private readonly TaxSending _taxes;
    private readonly NightlyBackup _backup;

    private SiteNode(
        DataFolder folder, string source, WebApplication web, EngineApi api, QueryEngine queries, CloudSending? sending, TaxSending taxes, NightlyBackup backup) =>
        (_folder, _source, _web, _api, Queries, _sending, _taxes, _backup) = (folder, source, web, api, queries, sending, taxes, backup);

    /// <summary>Carries out commands. Screens learn about each one.</summary>
    public IEngine Engine => _api.Engine;

    /// <summary>Answers queries.</summary>
    public IEngineQueries Queries { get; }

    /// <summary>Where it listens.</summary>
    public Uri Address => new(_web.Urls.First());

    /// <summary>What other devices open to connect, or null if only this computer can.</summary>
    public string? AddressForOthers => NetworkAddress.Find(Address, NetworkAddress.ReadOwn());

    /// <summary>Prepares the database and starts to listen.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>The node. Dispose it to stop.</returns>
    public static async Task<SiteNode> StartAsync(SiteNodeOptions options, CancellationToken cancel = default)
    {
        var folder = DataFolder.Open(options.DataFolder);
        var source = new SqliteConnectionStringBuilder { DataSource = folder.Database }.ConnectionString;
        WebApplication? web = null;
        try
        {
            var ids = new SystemIdSource(options.Time);
            var nodeId = folder.ReadNodeId(ids);
            var modules = new ModuleHost(options.Modules);
            var database = new SqliteDatabase(source, nodeId, options.Time, ids);
            await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);

            web = CreateWeb(options, folder);
            var notices = new LoggedNotices(web.Services.GetRequiredService<ILogger<LoggedNotices>>());
            var commands = new CommandEngine(database, options.Time, modules, CreateHandlers(ids, notices, modules, options.Time, options.Connectors));
            var queries = new QueryEngine(database, options.Time, modules, EngineHandlers.CreateQueries());
            var api = new EngineApi(commands, queries, database, modules, options.Time, web.Services.GetRequiredService<ILogger<EngineApi>>());
            api.Map(web, web.Lifetime.ApplicationStopping);
            var listening = web;
            ScreenPages.Map(web, async stop => await database.FindSiteAsync(stop) is { } site
                ? new StartInfo(site.BusinessId, site.SiteId, NetworkAddress.Find(new Uri(listening.Urls.First()), NetworkAddress.ReadOwn()))
                : null);
            var key = options.Cloud is null ? null : folder.ReadCloudKey();
            await web.StartAsync(cancel).ConfigureAwait(false);
            var sending = options.Cloud is { } cloud && key is not null
                ? new CloudSending(database, api.Engine, cloud, nodeId, key, options.Time, web.Services.GetRequiredService<ILogger<CloudSending>>()) : null;
            var taxes = new TaxSending(
                database, api.Engine, api.NextChangeAsync, options.Connectors, nodeId, ids, options.TaxTimes, web.Services.GetRequiredService<ILogger<TaxSending>>());
            var backups = new BackupFolder(options.BackupFolder ?? folder.Backups);
            var secrets = new SystemSecretSource();
            var backup = new NightlyBackup(
                database, backups, () => new BackupMaker(source, folder.WorkFile, backups, folder.ReadRecoveryKey(secrets), secrets, options.ReadFreeSpace),
                options.BackupTimes, options.Time, web.Services.GetRequiredService<ILogger<NightlyBackup>>());
            return new SiteNode(folder, source, web, api, queries, sending, taxes, backup);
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

        async Task StopAsync()
        {
            if (web is not null) await web.DisposeAsync().ConfigureAwait(false);
            Close(source, folder);
        }
    }

    /// <summary>Waits until Windows, or someone at the keyboard, stops the program.</summary>
    /// <returns>A task that ends then.</returns>
    public Task WaitForStopAsync() => _web.WaitForShutdownAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _backup.DisposeAsync().ConfigureAwait(false);
        await _taxes.DisposeAsync().ConfigureAwait(false);
        if (_sending is not null) await _sending.DisposeAsync().ConfigureAwait(false);
        await _web.StopAsync().ConfigureAwait(false);
        await _web.DisposeAsync().ConfigureAwait(false);
        _api.Dispose();

        Close(_source, _folder);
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
            new CommandEngine(null!, TimeProvider.System, modules, CreateHandlers(new SystemIdSource(TimeProvider.System), new LoggedNotices(null), modules, TimeProvider.System, [])).Handlers,
            new QueryEngine(null!, TimeProvider.System, modules, EngineHandlers.CreateQueries()), null!);
    }

    private static IReadOnlyList<ICommandHandler> CreateHandlers(IIdSource ids, LoggedNotices notices, ModuleHost modules, TimeProvider time, IReadOnlyList<ITaxConnector> connectors)
    {
        var secrets = new SystemSecretSource();
        return EngineHandlers.CreateAll(ids, secrets, new PinHasher(secrets), notices, modules, time, connectors);
    }

    private static WebApplication CreateWeb(SiteNodeOptions options, DataFolder folder)
    {
        // A service starts in a folder of Windows, so the program names its own.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.WebHost.UseUrls(options.Address);
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = LargestRequest;
        });
        builder.Services.AddWindowsService(service => service.ServiceName = "Business Engine");
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddProvider(new LogFileProvider(folder.Logs, options.Time));
        return builder.Build();
    }
}
