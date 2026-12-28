using Engine.Runtime;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;
using Engine.Storage.Schema;
using Engine.Storage.Sql;
using Engine.Storage.Stores;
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
            return new SqlEngineTransaction(connection, transaction, new SqlScope(session, businessId, siteId, nodeId, time, ids));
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
        await new SqlSession(connection, null).ExecuteAsync(Safety, cancel).ConfigureAwait(false);
        return connection;
    }
}
