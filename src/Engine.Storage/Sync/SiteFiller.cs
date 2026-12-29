using System.Text.Json;
using Engine.Core.Refusals;

namespace Engine.Storage.Sync;

/// <summary>Fills the empty database of a computer that replaces another one.</summary>
/// <param name="database">The database. Nobody works with it yet.</param>
/// <param name="businessId">The business.</param>
/// <param name="siteId">The site.</param>
public sealed class SiteFiller(SqliteDatabase database, Guid businessId, Guid siteId)
{
    /// <summary>What has to be filled, in this order.</summary>
    public IReadOnlyList<string> Tables => database.SyncedTables;

    /// <summary>Finds the last row of a table, which tells where to go on.</summary>
    /// <param name="table">The table.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Its keys as JSON, or null if the table is empty.</returns>
    public Task<string?> FindLastAsync(string table, CancellationToken cancel) => database.ReadAsync(
        async session =>
        {
            var keys = await session.QueryAsync(
                "SELECT name FROM pragma_table_info(@table) WHERE pk > 0 ORDER BY cid", r => r.GetString(0), cancel, ("table", Known(table))).ConfigureAwait(false);
            return (await session.QueryAsync(
                $"SELECT {OutboxTriggers.RowAsJson(keys, string.Empty)} FROM {table} ORDER BY {string.Join(", ", keys.Select(k => $"{k} DESC"))} LIMIT 1",
                r => r.GetString(0), cancel).ConfigureAwait(false)).SingleOrDefault();
        },
        cancel);

    /// <summary>Adds rows, all or none.</summary>
    /// <param name="table">The table.</param>
    /// <param name="rows">The rows as JSON.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when they are saved.</returns>
    /// <exception cref="RefusedException">The cloud knows more than this program.</exception>
    public Task AddAsync(string table, IReadOnlyList<string> rows, CancellationToken cancel) => database.WriteAsync(
        async session =>
        {
            if (rows.Count == 0) return;
            var columns = await OutboxTriggers.ReadColumnsAsync(session, Known(table), cancel).ConfigureAwait(false);
            using (var first = JsonDocument.Parse(rows[0]))
            {
                if (first.RootElement.EnumerateObject().Select(p => p.Name).FirstOrDefault(c => !columns.Contains(c)) is { } unknown)
                    throw new RefusedException("sync.site-too-old", $"This program does not know '{table}.{unknown}' yet. Install the newest one.");
            }

            await session.ExecuteAsync(
                $"INSERT INTO {table} ({string.Join(", ", columns)}) SELECT {string.Join(", ", columns.Select(c => $"json_extract(value, '$.{c}')"))} FROM json_each(@rows)",
                cancel, ("rows", $"[{string.Join(',', rows)}]")).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Begins to note every change for the cloud, which has everything that is here now.</summary>
    /// <param name="settingsVersion">The version of the settings in the cloud, or 0 if the business manages them at the site.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when the database can be used.</returns>
    public Task FinishAsync(long settingsVersion, CancellationToken cancel) => database.WriteAsync(
        session => session.ExecuteAsync(
            "INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count, settings_version) VALUES (@business, @site, 0, 0, @version)",
            cancel, ("business", businessId), ("site", siteId), ("version", settingsVersion)),
        cancel);

    private string Known(string table) => database.SyncedTables.Contains(table) ? table : throw new ArgumentException($"{table} does not come from the cloud.", nameof(table));
}
