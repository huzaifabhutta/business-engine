using Engine.Core.Health;
using Engine.Core.Taxes;
using Engine.Runtime;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;
using Engine.Storage.Schema;
using Engine.Storage.Sql;
using Engine.Storage.Stores;
using Engine.Storage.Sync;
using Microsoft.Data.Sqlite;

namespace Engine.Storage;

/// <summary>The database file of one site.</summary>
/// <param name="connectionString">Where the file is.</param>
/// <param name="nodeId">The computer that records events.</param>
/// <param name="time">The clock.</param>
/// <param name="ids">Gives new IDs.</param>
public sealed class SqliteDatabase(string connectionString, Guid nodeId, TimeProvider time, IIdSource ids) : IEngineDatabase
{
    // A confirmed sale must survive a power cut, so every commit waits until the disk has it.
    // Connections are used again, so one that was only for reading must be opened up first.
    private const string Safety = "PRAGMA query_only = OFF; PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL; PRAGMA foreign_keys = ON;";

    /// <summary>
    /// Whether every commit waits until the disk has it. Only for invented records that are made again if the power fails, this may be off.
    /// </summary>
    public bool WaitsForDisk { get; init; } = true;

    /// <summary>
    /// SQLite counts the memory that it uses, and all threads wait in line for that one counter. Nothing here reads it. It can only be
    /// switched off before the first database is opened.
    /// </summary>
    static SqliteDatabase()
    {
        SQLitePCL.Batteries_V2.Init();
        _ = SQLitePCL.raw.sqlite3_config(SQLitePCL.raw.SQLITE_CONFIG_MEMSTATUS, 0);
    }

    /// <summary>The tables that are copied to the cloud, in the order of a complete copy. Known after preparing.</summary>
    internal IReadOnlyList<string> SyncedTables { get; private set; } = [];

    /// <summary>The tables with settings. Known after preparing.</summary>
    internal IReadOnlyList<string> SettingsTables { get; private set; } = [];

    /// <summary>Creates the file if needed, and brings it to the newest structure.</summary>
    /// <param name="modules">The own tables of the modules.</param>
    /// <param name="cancel">Stops between steps.</param>
    /// <returns>A task that ends when the database can be used.</returns>
    public async Task PrepareAsync(IReadOnlyList<ModuleStructure> modules, CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            await StructureUpdater.UpdateAsync(connection, new SqliteDialect(), "engine", StructureStep.Engine, cancel).ConfigureAwait(false);
            foreach (var module in modules)
                await StructureUpdater.UpdateAsync(connection, new SqliteDialect(), module.Module, ModuleTableRules.Check(module), cancel).ConfigureAwait(false);

            SyncedTables = [.. Sync.SyncedTables.Engine, .. modules.SelectMany(ModuleTableRules.TablesOf)];
            SettingsTables = Sync.SettingsTables.All(modules);
            await OutboxTriggers.UpdateAsync(connection, SyncedTables, SettingsTables, cancel).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public Task<IEngineTransaction> BeginAsync(Guid businessId, Guid siteId, CancellationToken cancel) =>
        BeginAsync(businessId, siteId, isReadOnly: false, cancel);

    /// <inheritdoc/>
    public Task<IEngineTransaction> BeginReadAsync(Guid businessId, Guid siteId, CancellationToken cancel) =>
        BeginAsync(businessId, siteId, isReadOnly: true, cancel);

    /// <summary>Finds the site whose settings are in this file. A file has only one.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The site, or null if it is not set up yet.</returns>
    public async Task<(Guid BusinessId, Guid SiteId)?> FindSiteAsync(CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            var sites = await new SqlSession(connection, null).QueryAsync(
                "SELECT business_id, site_id FROM site_settings ORDER BY applied_at DESC LIMIT 1", r => (r.GetGuid(0), r.GetGuid(1)), cancel).ConfigureAwait(false);
            return sites.Count == 0 ? null : sites[0];
        }
    }

    /// <summary>Finds out whether this file holds test sales or real ones.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The mode of its site, or null if it belongs to none.</returns>
    public async Task<OperatingMode?> FindModeAsync(CancellationToken cancel)
    {
        if (await FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return null;
        var transaction = await BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false)) return (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.Mode;
    }

    /// <summary>Finds when something was last recorded.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The time of the last entry of the audit log, which every change writes to.</returns>
    public Task<DateTimeOffset> FindLastEntryTimeAsync(CancellationToken cancel) => ReadAsync(
        async session => (await session.QueryAsync(
            "SELECT MAX(written_at) FROM audit_entries", r => r.GetStringOrNull(0) is { } at ? SqlText.ToTime(at) : DateTimeOffset.MinValue, cancel).ConfigureAwait(false)).Single(),
        cancel);

    /// <summary>Finds out whether this site sends its records to the cloud.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>True if it ever began to.</returns>
    public Task<bool> IsSendingToCloudAsync(CancellationToken cancel) => ReadAsync(
        async session => (await session.QueryAsync("SELECT 1 FROM sync_state", _ => true, cancel).ConfigureAwait(false)).Count > 0, cancel);

    /// <summary>Counts all invoices and returns, to compare this file with an older one.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>How many there are.</returns>
    public Task<int> CountDocumentsAsync(CancellationToken cancel) => ReadAsync(
        async session => (await session.QueryAsync("SELECT COUNT(*) FROM documents", r => r.GetInt32(0), cancel).ConfigureAwait(false)).Single(), cancel);

    /// <summary>Finds damage in a database file that nobody uses.</summary>
    /// <param name="connectionString">Where the file is.</param>
    /// <param name="cancel">Stops before the check.</param>
    /// <returns>What is damaged, or null if nothing is.</returns>
    public static async Task<string?> FindDamageAsync(string connectionString, CancellationToken cancel)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancel).ConfigureAwait(false);
            return await DatabaseCheck.FindDamageAsync(connection, isThorough: false, cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Puts everything into the one file, and closes it, so that it can be moved.</summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when nobody uses the file any more.</returns>
    public async Task FinishFileAsync(CancellationToken cancel)
    {
        // The log can only be ended when nobody else has the file open.
        using var pool = new SqliteConnection(connectionString);
        SqliteConnection.ClearPool(pool);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancel).ConfigureAwait(false);
            await new SqlSession(connection, null).ExecuteAsync("PRAGMA journal_mode = DELETE", cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Writes down what the program sees of this computer, for the staff and for support.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="computer">What it sees.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it was noted.</returns>
    public Task NoteComputerAsync(Guid businessId, Guid siteId, ComputerCondition computer, CancellationToken cancel) => WriteAsync(
        async session =>
        {
            await SqlHealthStore.NoteAsync(session, businessId, siteId, nodeId, computer, time.GetUtcNow(), cancel).ConfigureAwait(false);
            await SiteOutbox.MarkEndAsync(session, businessId, siteId, cancel).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Changes what the engine notes about sending and about the computer. Records of the business only change by commands.</summary>
    internal async Task WriteAsync(Func<SqlSession, Task> work, CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            var transaction = connection.BeginTransaction(deferred: false);
            await using (transaction.ConfigureAwait(false))
            {
                await work(new SqlSession(connection, transaction)).ConfigureAwait(false);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Reads the data of one moment, without waiting for anyone who writes.</summary>
    internal async Task<T> ReadAsync<T>(Func<SqlSession, Task<T>> work, CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            var transaction = connection.BeginTransaction(deferred: true);
            await using (transaction.ConfigureAwait(false)) return await work(new SqlSession(connection, transaction)).ConfigureAwait(false);
        }
    }

    internal async Task<(string Journal, string Synchronous)> ReadSafetySettingsAsync(CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            var session = new SqlSession(connection, null);
            var journal = await session.QueryAsync("PRAGMA journal_mode", r => r.GetString(0), cancel).ConfigureAwait(false);
            var synchronous = await session.QueryAsync("PRAGMA synchronous", r => r.GetString(0), cancel).ConfigureAwait(false);
            return (journal.Single(), synchronous.Single());
        }
    }

    private async Task<IEngineTransaction> BeginAsync(Guid businessId, Guid siteId, bool isReadOnly, CancellationToken cancel)
    {
        var connection = await OpenAsync(cancel).ConfigureAwait(false);
        try
        {
            if (isReadOnly) await new SqlSession(connection, null).ExecuteAsync("PRAGMA query_only = ON", cancel).ConfigureAwait(false);

            // SQLite lets only one transaction write at a time. A writing one claims that place at once, and a reading one never does.
            var transaction = connection.BeginTransaction(deferred: isReadOnly);
            var session = new SqlSession(connection, transaction);
            return new SqlEngineTransaction(connection, transaction, new SqlScope(session, businessId, siteId, nodeId, time, ids) { SettingsTables = SettingsTables })
            {
                BeforeCommit = () => SiteOutbox.MarkEndAsync(session, businessId, siteId, CancellationToken.None),
            };
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancel)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancel).ConfigureAwait(false);
        await new SqlSession(connection, null).ExecuteAsync(WaitsForDisk ? Safety : Safety.Replace("synchronous = FULL", "synchronous = OFF", StringComparison.Ordinal), cancel).ConfigureAwait(false);
        return connection;
    }
}
