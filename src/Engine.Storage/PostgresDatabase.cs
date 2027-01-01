using System.Data;
using Engine.Runtime;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;
using Engine.Storage.Schema;
using Engine.Storage.Sql;
using Engine.Storage.Stores;
using Engine.Storage.Sync;
using Npgsql;

namespace Engine.Storage;

/// <summary>The cloud database, which holds many businesses and keeps them apart.</summary>
/// <param name="connectionString">Signs in as a user that owns nothing and cannot switch off the separation.</param>
/// <param name="nodeId">The computer that records events.</param>
/// <param name="time">The clock.</param>
/// <param name="ids">Gives new IDs.</param>
public sealed class PostgresDatabase(string connectionString, Guid nodeId, TimeProvider time, IIdSource ids) : IEngineDatabase, IAsyncDisposable
{
    private readonly NpgsqlDataSource _source = NpgsqlDataSource.Create(connectionString);

    /// <summary>The computer that records what is changed in the cloud itself.</summary>
    internal Guid NodeId => nodeId;

    /// <summary>The clock.</summary>
    internal TimeProvider Time => time;

    /// <summary>Brings a database to the newest structure. Needs a user that owns the tables.</summary>
    /// <param name="ownerConnectionString">Signs in as the owner.</param>
    /// <param name="modules">The own tables of the modules.</param>
    /// <param name="cancel">Stops between steps.</param>
    /// <returns>A task that ends when the database can be used.</returns>
    public static async Task PrepareAsync(string ownerConnectionString, IReadOnlyList<ModuleStructure> modules, CancellationToken cancel)
    {
        var connection = new NpgsqlConnection(ownerConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancel).ConfigureAwait(false);
            await StructureUpdater.UpdateAsync(connection, new PostgresDialect(), "engine", StructureStep.Engine, cancel).ConfigureAwait(false);
            foreach (var module in modules)
                await StructureUpdater.UpdateAsync(connection, new PostgresDialect(), module.Module, ModuleTableRules.Check(module), cancel).ConfigureAwait(false);
            await StructureUpdater.UpdateAsync(connection, new PostgresDialect(), "team", StructureStep.Team, cancel).ConfigureAwait(false);
            await SettingsNotes.UpdateAsync(connection, SettingsTables.All(modules), cancel).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public Task<IEngineTransaction> BeginAsync(Guid businessId, Guid siteId, CancellationToken cancel) =>
        BeginAsync(businessId, siteId, isReadOnly: false, cancel);

    /// <inheritdoc/>
    public Task<IEngineTransaction> BeginReadAsync(Guid businessId, Guid siteId, CancellationToken cancel) =>
        BeginAsync(businessId, siteId, isReadOnly: true, cancel);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _source.DisposeAsync();

    /// <summary>Reads the data of one moment.</summary>
    internal async Task<T> ReadAsync<T>(Guid businessId, Guid siteId, Func<SqlSession, Task<T>> work, CancellationToken cancel)
    {
        var (connection, transaction, session) = await OpenAsync(businessId, siteId, isReadOnly: true, cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            await using (transaction.ConfigureAwait(false)) return await work(session).ConfigureAwait(false);
        }
    }

    /// <summary>Saves what a site has sent. Everything else in this database only changes by commands.</summary>
    internal async Task<T> WriteAsync<T>(Guid businessId, Guid siteId, Func<SqlSession, Task<T>> work, CancellationToken cancel)
    {
        var (connection, transaction, session) = await OpenAsync(businessId, siteId, isReadOnly: false, cancel).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            await using (transaction.ConfigureAwait(false))
            {
                var result = await work(session).ConfigureAwait(false);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                return result;
            }
        }
    }

    private async Task<IEngineTransaction> BeginAsync(Guid businessId, Guid siteId, bool isReadOnly, CancellationToken cancel)
    {
        var (connection, transaction, session) = await OpenAsync(businessId, siteId, isReadOnly, cancel).ConfigureAwait(false);
        return new SqlEngineTransaction(connection, transaction, new SqlScope(session, businessId, siteId, nodeId, time, ids));
    }

    private async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction, SqlSession Session)> OpenAsync(
        Guid businessId, Guid siteId, bool isReadOnly, CancellationToken cancel)
    {
        var connection = await _source.OpenConnectionAsync(cancel).ConfigureAwait(false);
        try
        {
            // While reading, all questions must see the same moment, or the figures of one report would not agree.
            var level = isReadOnly ? IsolationLevel.RepeatableRead : IsolationLevel.ReadCommitted;
            var transaction = await connection.BeginTransactionAsync(level, cancel).ConfigureAwait(false);
            var session = new SqlSession(connection, transaction);
            if (isReadOnly) await session.ExecuteAsync("SET TRANSACTION READ ONLY", cancel).ConfigureAwait(false);

            // Shows only this business until the transaction ends.
            await session.QueryAsync(
                $"SELECT set_config('{PostgresDialect.BusinessSetting}', @business, true)", _ => 0, cancel, ("business", businessId.ToString()))
                .ConfigureAwait(false);

            // Waits until no other transaction of the site is writing.
            if (!isReadOnly)
            {
                await session.QueryAsync("SELECT pg_advisory_xact_lock(hashtextextended(@site, 0))", _ => 0, cancel, ("site", siteId.ToString()))
                    .ConfigureAwait(false);
            }

            return (connection, transaction, session);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
