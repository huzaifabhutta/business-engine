using Engine.Core.Refusals;
using Engine.Runtime.Recovery;

namespace Engine.Storage.Sync;

/// <summary>Reads what a computer recorded and never sent to the cloud.</summary>
/// <param name="database">A copy of its database, prepared by this program.</param>
/// <param name="businessId">The business.</param>
/// <param name="siteId">The site.</param>
public sealed class UnsentReader(SqliteDatabase database, Guid businessId, Guid siteId)
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    // Work jobs were printed long ago, the health is that of the old computer, and what was sold out then may be here now.
    private static readonly string[] NotNeeded = ["jobs", "site_health", "sold_out"];

    /// <summary>Reads everything that is missing in the cloud, as it was at the end.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The records.</returns>
    /// <exception cref="RefusedException">The computer never sent anything, so nobody knows what is missing.</exception>
    public Task<UnsentRecords> ReadAsync(CancellationToken cancel) => database.ReadAsync(
        async session =>
        {
            (string, object?)[] site = [("business", businessId), ("site", siteId)];
            var confirmed = await session.QueryAsync($"SELECT confirmed_number FROM sync_state WHERE {OfThisSite}", r => r.GetInt64(0), cancel, site).ConfigureAwait(false);
            if (confirmed.Count == 0) throw new RefusedException("sync.never-connected", "That computer never sent its records to the cloud.");

            var nodes = await session.QueryAsync($"SELECT node_id FROM audit_ends WHERE {OfThisSite}", r => r.GetGuid(0), cancel, site).ConfigureAwait(false);
            var tables = new List<UnsentTable>();
            var settings = 0;
            foreach (var table in database.SyncedTables.Except(NotNeeded))
            {
                var keys = await session.QueryAsync(
                    "SELECT name FROM pragma_table_info(@table) WHERE pk > 0 ORDER BY pk", r => r.GetString(0), cancel, ("table", table)).ConfigureAwait(false);
                var unsent = Unsent(table, keys);
                if (database.SettingsTables.Contains(table))
                {
                    settings += (int)(await session.QueryAsync($"SELECT COUNT(*) FROM ({unsent})", r => r.GetInt64(0), cancel, [.. site, ("confirmed", confirmed[0])])
                        .ConfigureAwait(false)).Single();
                    continue;
                }

                var columns = await OutboxTriggers.ReadColumnsAsync(session, table, cancel).ConfigureAwait(false);

                // What modules keep about an order goes with it as a whole, or it would not fit together.
                var isPartOfOrder = !SyncedTables.Engine.Contains(table) && columns.Contains("order_id");
                var (wanted, by) = isPartOfOrder ? (Unsent("orders", ["order_id"]), ["order_id"]) : (unsent, keys);
                var rows = await session.QueryAsync(
                    $"""
                    WITH unsent AS MATERIALIZED ({wanted})
                    SELECT {OutboxTriggers.RowAsJson(columns, "t.")} FROM unsent u JOIN {table} t ON {string.Join(" AND ", by.Select(k => $"t.{k} = u.{k}"))} ORDER BY t.rowid
                    """,
                    r => r.GetString(0), cancel, [.. site, ("confirmed", confirmed[0])]).ConfigureAwait(false);
                if (rows.Count > 0) tables.Add(new UnsentTable(table, rows));
            }

            return new UnsentRecords(nodes, tables, settings);
        },
        cancel);

    // Only the keys, because the table itself has the newest state with all columns of this program.
    private static string Unsent(string table, IReadOnlyList<string> keys) =>
        $"SELECT DISTINCT {string.Join(", ", keys.Select(k => $"json_extract(row_json, '$.{k}') AS {k}"))} FROM outbox WHERE {OfThisSite} AND number > @confirmed AND table_name = '{table}'";
}
